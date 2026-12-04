using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Beacon.Core.Services;
using Microsoft.Extensions.Logging;

namespace Beacon.App.Services;

/// <summary>一次自更新的准备结果：helper 已启动则 Ready=true，否则 Error 为可读原因。</summary>
public sealed record SelfUpdateResult(bool Ready, string Error)
{
    public static SelfUpdateResult Ok() => new(true, "");
    public static SelfUpdateResult Fail(string error) => new(false, error);
}

/// <summary>
/// 应用内自更新（下载 → 校验 → 启动独立 updater 进程）。
/// 关键设计：运行的 exe 无法替换自己，所以实际替换由一个独立 PowerShell helper 完成；
/// 本服务只做「准备好一切并启动 helper」，随后 UI 调 App.ShutdownForUpdate() 退出，
/// helper 等旧进程消失后装新版本并拉起。配置在 %APPDATA%\Beacon，与程序目录分离，天然保留。
/// </summary>
public sealed class SelfUpdateService
{
    private const string ReleaseApi = "https://api.github.com/repos/cuihairu/beacon/releases/latest";
    // 发布元数据（release JSON + SHA256SUMS）是轻量请求，失败要快；资产 ~70MB 在慢网实测需 4-5
    // 分钟，早期统一 120s 会把下载拦腰砍断并误报「下载失败」——两者分开给超时。
    private const int MetadataTimeoutSeconds = 30;
    private const int DownloadTimeoutSeconds = 600;

    private static readonly HttpClient Http = CreateClient();
    // 资产下载单独一路：GitHub 资产端点只有在 Accept 恰为 application/octet-stream 时
    // 才返回文件本体；默认头里的 application/vnd.github+json 会让它返回 asset 的 JSON 元数据。
    private static readonly HttpClient AssetHttp = CreateClient(assetChannel: true);

    private readonly ILogger? _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    // 必须声明泛型 ILogger<SelfUpdateService>：容器只注册 ILogger<>（AddLogging），
    // 裸 ILogger 参数会让 GetRequiredService<SelfUpdateService>() 在用户点「安装更新」时才抛
    // 「Unable to resolve service」，整个自更新链路静默失效。
    public SelfUpdateService(ILogger<SelfUpdateService>? logger) => _logger = logger;

    /// <summary>
    /// 下载并校验最新正式版资产，写好 updater 脚本并启动 helper。
    /// 返回 Ready 后调用方必须立刻退出本进程（App.ShutdownForUpdate），否则 helper 会强杀旧进程。
    /// 任何失败都返回 Fail（不抛），绝不把用户留在半更新状态。
    /// </summary>
    public async Task<SelfUpdateResult> PrepareAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            using var metadataTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            metadataTimeout.CancelAfter(TimeSpan.FromSeconds(MetadataTimeoutSeconds));
            var metadataToken = metadataTimeout.Token;

            var releaseJson = await Http.GetStringAsync(ReleaseApi, metadataToken);
            var kind = DetectInstallKind();
            var sumsUrl = ExtractSumsUrl(releaseJson);
            if (sumsUrl is null)
            {
                return SelfUpdateResult.Fail("发布资产缺少 SHA256SUMS，无法校验下载完整性。");
            }
            string sums;
            using (var sumsResponse = await GetOctetAsync(sumsUrl, metadataToken))
            {
                sumsResponse.EnsureSuccessStatusCode();
                sums = await sumsResponse.Content.ReadAsStringAsync(metadataToken);
            }

            var decision = SelfUpdatePlan.Choose(releaseJson, sums, kind);
            if (!decision.Ok)
            {
                return SelfUpdateResult.Fail(DescribeFailure(decision.Reason));
            }
            var asset = decision.Chosen!;

            var workDir = Path.Combine(Path.GetTempPath(), "beacon-selfupdate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDir);
            var packagePath = Path.Combine(workDir, asset.Name);
            try
            {
                using var downloadTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                downloadTimeout.CancelAfter(TimeSpan.FromSeconds(DownloadTimeoutSeconds));
                var downloadToken = downloadTimeout.Token;
                using (var response = await GetOctetAsync(asset.DownloadUrl, downloadToken))
                {
                    response.EnsureSuccessStatusCode();
                    await using var file = File.Create(packagePath);
                    await response.Content.CopyToAsync(file, downloadToken);
                }

                var actual = SelfUpdatePlan.Sha256OfFile(packagePath);
                if (!string.Equals(actual, asset.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    _logger?.LogWarning("自更新校验失败：{Asset} 期望 {Expected}，实际 {Actual}", asset.Name, asset.Sha256, actual);
                    return SelfUpdateResult.Fail("下载校验失败（SHA256 不匹配），已放弃安装。");
                }

                var currentExe = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(currentExe))
                {
                    return SelfUpdateResult.Fail("无法确定当前程序路径，已放弃安装。");
                }
                var appDir = Path.GetDirectoryName(currentExe);
                if (string.IsNullOrWhiteSpace(appDir))
                {
                    return SelfUpdateResult.Fail("无法确定当前程序目录，已放弃安装。");
                }

                var scriptPath = Path.Combine(workDir, "beacon-updater.ps1");
                var oldPid = Environment.ProcessId;
                var script = BuildUpdaterScript(oldPid, kind, packagePath, appDir, Path.GetFileName(currentExe));
                File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = workDir,
                };
                // 所有路径经单引号转义后由 param() 接收，避免空格/单引号注入。
                psi.ArgumentList.Add("-NoProfile");
                psi.ArgumentList.Add("-ExecutionPolicy");
                psi.ArgumentList.Add("Bypass");
                psi.ArgumentList.Add("-File");
                psi.ArgumentList.Add(scriptPath);

                var helper = Process.Start(psi);
                if (helper is null)
                {
                    return SelfUpdateResult.Fail("无法启动更新助手进程，已放弃安装。");
                }
                _logger?.LogInformation("自更新助手已启动：pid={Pid}，资产={Asset}，形态={Kind}，工作目录={WorkDir}",
                    helper.Id, asset.Name, kind, workDir);
                return SelfUpdateResult.Ok();
            }
            catch (OperationCanceledException)
            {
                return SelfUpdateResult.Fail("下载超时或被取消，已放弃安装。");
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "自更新准备失败");
                return SelfUpdateResult.Fail("下载或校验失败：" + ex.Message);
            }
        }
        catch (OperationCanceledException)
        {
            return SelfUpdateResult.Fail("检查发布信息超时，已放弃安装。");
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "读取发布信息失败");
            return SelfUpdateResult.Fail("读取发布信息失败：" + ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>安装版判定： exe 位于 %LOCALAPPDATA%\Beacon 且同目录有 unins000.exe。</summary>
    public static SelfUpdatePlan.InstallKind DetectInstallKind(string? processPath = null)
    {
        var exe = processPath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            return SelfUpdatePlan.InstallKind.Portable;
        }
        var appDir = Path.GetDirectoryName(exe);
        if (appDir is null)
        {
            return SelfUpdatePlan.InstallKind.Portable;
        }
        var localAppBeacon = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Beacon");
        return string.Equals(Path.GetFullPath(appDir), Path.GetFullPath(localAppBeacon), StringComparison.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(appDir, "unins000.exe"))
                ? SelfUpdatePlan.InstallKind.Setup
                : SelfUpdatePlan.InstallKind.Portable;
    }

    /// <summary>
    /// 下载 release 资产：GitHub 资产端点必须带 Accept: application/octet-stream 才返回文件本体
    /// （混入 application/vnd.github+json 会返回 asset 的 JSON 元数据，导致 SHA256 校验必失败）。
    /// 走独立 AssetHttp 且用 ResponseHeadersRead，让 ~70MB 包流式落盘，不一次性进内存。
    /// browser_download_url 回退场景带同样 header 也无害。
    /// </summary>
    private static async Task<HttpResponseMessage> GetOctetAsync(string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(
            new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/octet-stream"));
        return await AssetHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    private static string? ExtractSumsUrl(string releaseJson)
        => SelfUpdatePlan.ParseAssets(releaseJson).TryGetValue("SHA256SUMS", out var url) ? url : null;

    private static string DescribeFailure(SelfUpdatePlan.Failure reason) => reason switch
    {
        SelfUpdatePlan.Failure.BadTag => "远程版本标签无法解析，已放弃安装。",
        SelfUpdatePlan.Failure.NoAsset => "发布里找不到对应安装形态的资产，已放弃安装。",
        SelfUpdatePlan.Failure.NoChecksum => "校验单缺少该资产的 SHA256，已放弃安装。",
        _ => "发布信息不完整，已放弃安装。",
    };

    /// <summary>
    /// 生成 updater 脚本：路径全部经 Core 的单引号转义，脚本本身用 param() 接收，
    /// 不把任何路径拼进脚本代码体。helper 等旧进程退出后再替换，避免 exe 被锁定。
    /// </summary>
    private static string BuildUpdaterScript(
        int oldPid, SelfUpdatePlan.InstallKind kind, string packagePath, string appDir, string exeName)
    {
        if (!SelfUpdatePlan.TryQuotePsSingle(packagePath, out var qPackage)
            || !SelfUpdatePlan.TryQuotePsSingle(appDir, out var qAppDir)
            || !SelfUpdatePlan.TryQuotePsSingle(exeName, out var qExeName))
        {
            throw new InvalidOperationException("更新参数含非法字符，拒绝生成脚本。");
        }
        var mode = kind == SelfUpdatePlan.InstallKind.Setup ? "setup" : "portable";
        return $$"""
            param(
              [int]$OldPid = {{oldPid}},
              [string]$Mode = '{{mode}}',
              [string]$Package = {{qPackage}},
              [string]$AppDir = {{qAppDir}},
              [string]$ExeName = {{qExeName}}
            )
            $ErrorActionPreference = 'Stop'
            $log = Join-Path $env:TEMP 'beacon-updater.log'
            function Log($m) { Add-Content -LiteralPath $log -Value ("{0} {1}" -f (Get-Date -Format o), $m) }

            try {
              Log "updater start oldpid=$OldPid mode=$Mode"
              # 等旧进程退出（最多 30s），再替换——运行的 exe 无法自替换。
              for ($i = 0; $i -lt 60; $i++) {
                if (-not (Get-Process -Id $OldPid -ErrorAction SilentlyContinue)) { break }
                Start-Sleep -Milliseconds 500
              }
              if (Get-Process -Id $OldPid -ErrorAction SilentlyContinue) {
                Log 'old process still alive after 30s, abort'
                exit 2
              }

              if ($Mode -eq 'setup') {
                # Inno Setup 静默安装覆盖；默认保留 %APPDATA%\Beacon 配置。
                Log 'running silent installer'
                $p = Start-Process -FilePath $Package -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru -Wait
                Log "installer exit=$($p.ExitCode)"
                if ($p.ExitCode -ne 0) { exit 3 }
              } else {
                # 绿色版：解压到 staging → 清空程序目录旧文件 → 复制新文件。
                # 配置/凭据/历史在 %APPDATA%\Beacon（与程序目录分离），清空程序目录不会丢用户数据。
                $staging = Join-Path $env:TEMP ("beacon-unpack-" + [guid]::NewGuid().ToString('N'))
                Expand-Archive -LiteralPath $Package -DestinationPath $staging -Force
                Log "unpacked to $staging"
                Get-ChildItem -LiteralPath $AppDir -Force | Remove-Item -Recurse -Force
                Get-ChildItem -LiteralPath $staging -Force | Copy-Item -Destination $AppDir -Recurse -Force
                Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
              }

              $newExe = Join-Path $AppDir $ExeName
              if (-not (Test-Path -LiteralPath $newExe)) {
                Log "new exe missing: $newExe"
                exit 4
              }
              Log "launching $newExe"
              Start-Process -FilePath $newExe
              # 清理下载缓存（脚本自身文件可能仍被持有，失败无妨）。
              Remove-Item -LiteralPath (Split-Path -Parent $Package) -Recurse -Force -ErrorAction SilentlyContinue
              Log 'done'
            } catch {
              Log "ERROR: $($_.Exception.Message)"
              exit 1
            }
            """;
    }

    private static HttpClient CreateClient(bool assetChannel = false)
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(assetChannel ? DownloadTimeoutSeconds : MetadataTimeoutSeconds),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Beacon-SelfUpdate");
        if (!assetChannel)
        {
            client.DefaultRequestHeaders.Accept.Add(
                new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }
        return client;
    }
}
