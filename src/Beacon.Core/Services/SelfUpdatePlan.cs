using System.Text;
using System.Text.Json;

namespace Beacon.Core.Services;

/// <summary>
/// 自更新决策纯函数（无网络/无 IO）：从 GitHub release JSON 选资产、解析 SHA256SUMS、
/// 判定安装形态、转义 PowerShell 传给 updater 的参数。App 侧只负责下载与进程调度。
/// 全部逻辑在此可 Linux 单测，避免自更新这种高风险流程靠手工推理。
/// </summary>
public static class SelfUpdatePlan
{
    /// <summary>安装形态：决定用 Inno 静默安装还是 zip 目录替换。</summary>
    public enum InstallKind
    {
        /// <summary>Inno Setup 安装版（%LOCALAPPDATA%\Beacon 下有 unins000.exe）。</summary>
        Setup,

        /// <summary>绿色版（zip 解压到任意目录）。</summary>
        Portable,
    }

    /// <summary>选定资产：名字 + 下载 URL + 期望 SHA256（来自 SHA256SUMS）。</summary>
    public sealed record Asset(string Name, string DownloadUrl, string Sha256);

    /// <summary>版本标签解析失败 / 资产缺失 / 校验单缺项等决策失败的稳定原因枚举。</summary>
    public enum Failure
    {
        None = 0,
        BadTag,
        NoAsset,
        NoChecksum,
        BadChecksumFile,
    }

    /// <summary>决策结果：成功带 Asset，失败带 Failure（互斥）。</summary>
    public sealed record Decision(Asset? Chosen, Failure Reason)
    {
        public bool Ok => Chosen is not null && Reason == Failure.None;

        public static Decision Fail(Failure reason) => new(null, reason);
    }

    /// <summary>
    /// 从 release JSON 的 assets 里选资产。按安装形态给候选名（正签名优先，unsigned 降级在后），
    /// 逐个精确匹配 name；再从 SHA256SUMS 文本里取该名字的 hash。
    /// tag 形如 v0.1.2 / v2026.10.9；资产名形如 beacon-0.1.2-windows-x86_64-setup.exe
    /// 或 beacon-0.1.2-windows-x86_64-setup-unsigned.exe（签名降级后缀）。
    /// </summary>
    public static Decision Choose(string? releaseJson, string? sha256Sums, InstallKind kind)
    {
        if (releaseJson is null || sha256Sums is null)
        {
            return Decision.Fail(Failure.BadChecksumFile);
        }

        var tag = ExtractTagName(releaseJson);
        var version = UpdateCheck.Parse(tag);
        if (version is null || tag is null)
        {
            return Decision.Fail(Failure.BadTag);
        }

        var core = $"v{version.Value.Major}.{version.Value.Minor}.{version.Value.Patch}";
        // tag 可能是 v0.1.2 或 2026.10.9（无 v 前缀）；资产名恒用「不带 v」的版本号。
        var plain = core[1..];
        var baseName = $"beacon-{plain}-windows-x86_64";
        var candidates = kind == InstallKind.Setup
            ? new[] { $"{baseName}-setup.exe", $"{baseName}-setup-unsigned.exe" }
            : new[] { $"{baseName}.zip", $"{baseName}-unsigned.zip" };

        var assets = ParseAssets(releaseJson);
        foreach (var candidate in candidates)
        {
            if (!assets.TryGetValue(candidate, out var url))
            {
                continue;
            }
            var checksum = ExtractChecksum(sha256Sums, candidate);
            return checksum is null
                ? Decision.Fail(Failure.NoChecksum)
                : new Decision(new Asset(candidate, url, checksum), Failure.None);
        }
        return Decision.Fail(Failure.NoAsset);
    }

    /// <summary>从 release JSON 取 tag_name（与 UpdateCheck.ExtractTagName 同口径，此处独立避免反向依赖）。</summary>
    public static string? ExtractTagName(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("tag_name", out var tag)
                && tag.ValueKind == JsonValueKind.String
                    ? tag.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>解析 assets 数组为 name → 下载 URL 映射；任何畸形项跳过。
    /// 优先 GitHub API 资产端点（url，配 Accept: application/octet-stream 下载），回退
    /// browser_download_url——前者在国内网络比 github.com/releases/download 重定向更可达。</summary>
    public static Dictionary<string, string> ParseAssets(string json)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("assets", out var assets)
                || assets.ValueKind != JsonValueKind.Array)
            {
                return map;
            }
            foreach (var item in assets.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("name", out var nameProp)
                    || nameProp.ValueKind != JsonValueKind.String)
                {
                    continue;
                }
                var name = nameProp.GetString();
                string? url = null;
                if (item.TryGetProperty("url", out var apiProp)
                    && apiProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(apiProp.GetString()))
                {
                    url = apiProp.GetString();
                }
                else if (item.TryGetProperty("browser_download_url", out var browserProp)
                    && browserProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(browserProp.GetString()))
                {
                    url = browserProp.GetString();
                }
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(url))
                {
                    map[name!] = url!;
                }
            }
        }
        catch (JsonException)
        {
            // 畸形 release JSON 视作无资产，由 Choose 返回 NoAsset
        }
        return map;
    }

    /// <summary>
    /// 从 SHA256SUMS 文本取指定文件名的 hash（格式「&lt;64 hex&gt;  &lt;name&gt;」，gh sha256sum 口径）。
    /// 忽略空行/注释；文件名精确匹配（大小写敏感）。hash 必须是 64 位十六进制。
    /// </summary>
    public static string? ExtractChecksum(string sums, string fileName)
    {
        if (string.IsNullOrWhiteSpace(sums))
        {
            return null;
        }
        foreach (var raw in sums.Split('\n'))
        {
            var line = raw.TrimEnd('\r').Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }
            var space = line.IndexOfAny([' ', '\t']);
            if (space <= 0)
            {
                continue;
            }
            var hash = line[..space];
            var name = line[(space + 1)..].TrimStart(' ', '\t', '*');
            if (hash.Length == 64 && IsHex(hash) && string.Equals(name, fileName, StringComparison.Ordinal))
            {
                return hash.ToLowerInvariant();
            }
        }
        return null;
    }

    /// <summary>
    /// PowerShell 单引号字符串转义：单引号 doubling（''），不允许换行/嵌入控制字符。
    /// 用于把路径参数塞进 updater.ps1 的 param 调用——拒绝内嵌双引号与换行是仓库既有安全口径。
    /// </summary>
    public static bool TryQuotePsSingle(string? value, out string quoted)
    {
        quoted = "";
        if (string.IsNullOrEmpty(value) || value.Any(char.IsControl) || value.Contains('"'))
        {
            return false;
        }
        quoted = "'" + value.Replace("'", "''") + "'";
        return true;
    }

    /// <summary>计算文件 SHA256（hex 小写），供下载后校验；流式读取避免大文件一次性入内存。</summary>
    public static string Sha256OfFile(string path)
    {
        using var stream = File.OpenRead(path);
        using var sha = System.Security.Cryptography.SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }

    private static bool IsHex(string text) => text.All(Uri.IsHexDigit);
}
