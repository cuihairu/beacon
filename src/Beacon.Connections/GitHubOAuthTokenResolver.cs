using System.Collections.Concurrent;
using Beacon.Core.Abstractions;
using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Connections;

/// <summary>BEACON-OAUTH-002：GitHub 凭据读取事实单点。
/// 优先读 conn:{id} 的 access token；到期前（含 5 分钟 skew）用 conn:{id}:oauth 里的 refresh token
/// 静默换票，并把两份结果写回 DPAPI。旧 PAT 没有到期时刻 → 原样返回，行为完全兼容。
/// 同一 credentialRef 用 SemaphoreSlim 串行化，避免多组件同一拍并发刷新互相覆盖 refresh token。</summary>
public static class GitHubOAuthTokenResolver
{
    /// <summary>可选的非敏感配置键：GHES 自有 OAuth App 的 client_id；缺省回落环境变量。</summary>
    public const string ClientIdSettingKey = "oauth_client_id";

    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new();

    public static async Task<GitHubOAuthToken?> ResolveAsync(
        ConnectionConfig connection,
        ConnectionContext context,
        CancellationToken cancellationToken,
        string? defaultCredentialRef = null)
    {
        var credentialRef = connection.CredentialRef ?? defaultCredentialRef ?? "";
        var metadataRef = GitHubOAuthToken.MetadataRef(credentialRef);
        var access = (await context.Secrets.GetAsync(credentialRef).ConfigureAwait(false))?.Trim();
        var metadata = GitHubOAuthToken.TryDeserialize(
            await context.Secrets.GetAsync(metadataRef).ConfigureAwait(false));

        if (metadata is null
            || !GitHubOAuthToken.NeedsRefresh(metadata.ExpiresAt, DateTimeOffset.UtcNow))
        {
            return FromStored(access, metadata);
        }
        if (metadata.RefreshToken is not { Length: > 0 })
        {
            // 有到期时刻但没有 refresh token：无法静默续期，按现状返回，让 API 401 正常暴露。
            return FromStored(access, metadata);
        }

        var gate = Gates.GetOrAdd(credentialRef, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // 等锁期间别的组件可能已刷新完：重读一次，避免重复换票。
            access = (await context.Secrets.GetAsync(credentialRef).ConfigureAwait(false))?.Trim();
            metadata = GitHubOAuthToken.TryDeserialize(
                await context.Secrets.GetAsync(metadataRef).ConfigureAwait(false));
            if (metadata is null
                || !GitHubOAuthToken.NeedsRefresh(metadata.ExpiresAt, DateTimeOffset.UtcNow))
            {
                return FromStored(access, metadata);
            }
            if (metadata.RefreshToken is not { Length: > 0 })
            {
                return FromStored(access, metadata);
            }

            var clientId = ReadClientId(connection);
            if (clientId.Length == 0)
            {
                throw Reauth("missing_oauth_client_id");
            }
            var result = await GitHubOAuthRefresher
                .RefreshAsync(connection.Endpoint, clientId, metadata.RefreshToken, cancellationToken)
                .ConfigureAwait(false);
            if (result.Token is not { } fresh)
            {
                var error = result.Error ?? "invalid_response";
                if (DeviceFlowStateMachine.IsReauthRequiredError(error))
                {
                    // refresh token 本身失效：两份凭据一起清掉，避免旧 token 被反复重试。
                    await context.Secrets.DeleteAsync(metadataRef).ConfigureAwait(false);
                    await context.Secrets.DeleteAsync(credentialRef).ConfigureAwait(false);
                    throw Reauth(error);
                }
                // 网络抖动 / GitHub 临时故障：保留旧 token，下一拍自然重试。
                return FromStored(access, metadata);
            }

            // GitHub 轮换 refresh token 时响应可能不带新值（文档允许）：沿用旧值，别把续期链断掉。
            var merged = new GitHubOAuthToken(
                fresh.AccessToken,
                fresh.RefreshToken ?? metadata.RefreshToken,
                fresh.ExpiresAt,
                fresh.Scope ?? metadata.Scope);
            await context.Secrets.SetAsync(credentialRef, merged.AccessToken).ConfigureAwait(false);
            await context.Secrets.SetAsync(metadataRef, GitHubOAuthToken.Serialize(merged)).ConfigureAwait(false);
            return merged;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>只需要 access token 的调用点（Copilot、仓库选择器）走这个便捷入口。</summary>
    public static async Task<string?> ResolveAccessTokenAsync(
        ConnectionConfig connection,
        ConnectionContext context,
        CancellationToken cancellationToken,
        string? defaultCredentialRef = null)
        => (await ResolveAsync(connection, context, cancellationToken, defaultCredentialRef).ConfigureAwait(false))?.AccessToken;

    /// <summary>测试隔离：清掉锁表（不清 DPAPI 里的凭据）。</summary>
    internal static void ClearGatesForTests() => Gates.Clear();

    private static GitHubOAuthToken? FromStored(string? access, GitHubOAuthToken? metadata)
        => string.IsNullOrWhiteSpace(access)
            ? null
            : new GitHubOAuthToken(access, metadata?.RefreshToken, metadata?.ExpiresAt, metadata?.Scope);

    private static string ReadClientId(ConnectionConfig connection)
    {
        if (connection.Settings.TryGetValue(ClientIdSettingKey, out var configured)
            && !string.IsNullOrWhiteSpace(configured))
        {
            return configured.Trim();
        }
        return Environment.GetEnvironmentVariable("BEACON_GITHUB_CLIENT_ID")?.Trim() ?? "";
    }

    private static ConnectionException Reauth(string detail)
        => new(UiStrings.ConnGitHubRefreshReauth + $" ({detail})", ConnectionHealthState.Unauthorized);
}
