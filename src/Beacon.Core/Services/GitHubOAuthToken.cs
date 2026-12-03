using System.Text.Json;

namespace Beacon.Core.Services;

/// <summary>
/// GitHub OAuth 凭据元数据（BEACON-OAUTH-002）：access_token 之外新增 refresh_token 与到期时刻，
/// 让 device flow 的短效 token（8h）能静默续期，泄露窗口从「永久」收敛到 8 小时。
/// 纯数据 + 纯函数，可测；网络 I/O 由 Connections/App 侧负责。
/// </summary>
public sealed record GitHubOAuthToken(
    string AccessToken,
    string? RefreshToken,
    DateTimeOffset? ExpiresAt,
    string? Scope = null)
{
    /// <summary>凭据引用派生键：access_token 仍存 conn:{id}，元数据（含机密的 refresh_token）
    /// 单独存 conn:{id}:oauth——两者都只进 DPAPI，JSON 配置里永远只有 conn:{id} 引用。</summary>
    public static string MetadataRef(string credentialRef) => credentialRef + ":oauth";

    /// <summary>到期前多久开始刷新（秒）。避免恰好到期瞬间请求失败；8h token 提前 5 分钟足够。</summary>
    public const int RefreshSkewSeconds = 300;

    /// <summary>是否该刷新：无到期时刻（旧 PAT / 旧版长期 token）永不刷新，保持向后兼容。</summary>
    public static bool NeedsRefresh(DateTimeOffset? expiresAt, DateTimeOffset now)
        => expiresAt is { } at && at <= now.AddSeconds(RefreshSkewSeconds);

    /// <summary>从 GitHub token 端点响应解析三件套；HTTP 非成功或 error 字段非空返回 null。
    /// expires_in 缺失（旧 OAuth App 未开过期 token）→ ExpiresAt=null → 不刷新，退回长期 token 行为。</summary>
    public static GitHubOAuthToken? ParseResponse(string json, DateTimeOffset now)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            if (root.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(error.GetString()))
            {
                return null;
            }
            if (!root.TryGetProperty("access_token", out var access)
                || access.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(access.GetString()))
            {
                return null;
            }
            DateTimeOffset? expiresAt = null;
            if (root.TryGetProperty("expires_in", out var ttl)
                && ttl.ValueKind == JsonValueKind.Number
                && ttl.TryGetInt64(out var seconds) && seconds > 0)
            {
                expiresAt = now.AddSeconds(seconds);
            }
            var refresh = root.TryGetProperty("refresh_token", out var rt)
                          && rt.ValueKind == JsonValueKind.String
                ? rt.GetString()
                : null;
            var scope = root.TryGetProperty("scope", out var sc)
                        && sc.ValueKind == JsonValueKind.String
                ? sc.GetString()
                : null;
            return new GitHubOAuthToken(access.GetString()!, refresh, expiresAt, scope);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>元数据序列化（ camelCase，DPAPI 内保存）；反序列化坏数据返 null 而非抛，
    /// 避免一个坏 blob 把整个账号凭据链打挂。</summary>
    public static string Serialize(GitHubOAuthToken token)
        => JsonSerializer.Serialize(token, JsonOptions);

    public static GitHubOAuthToken? TryDeserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<GitHubOAuthToken>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>刷新 grant_type（RFC 6749 / GitHub device flow）。device flow 生成的 token
    /// 刷新时不需要 client_secret（官方明确），公开客户端可直接换。</summary>
    public const string RefreshGrantType = "refresh_token";

    /// <summary>申请设备码时叠加 offline_access，令单次登录也拿到 expiring token + refresh token，
    /// 无需在 GitHub App 后台全局开启（且对 GHES 无 effect 时自然降级为长期 token）。</summary>
    public const string DeviceFlowScope = "repo read:org offline_access";
}

/// <summary>token 端点换票结果：成功带新凭据；失败带 GitHub 的 error 码（bad_refresh_token 等）。</summary>
public sealed record GitHubOAuthRefreshResult(GitHubOAuthToken? Token, string? Error);
