using System.Net.Http;
using System.Net.Http.Headers;
using Beacon.Core.Services;

namespace Beacon.Connections;

/// <summary>BEACON-OAUTH-002：GitHub refresh_token 换票网络层（纯请求/响应，不碰密钥库）。
/// device flow 生成的 token 刷新时不需要 client_secret（GitHub 官方文档明确），
/// 所以这里只发 client_id + grant_type + refresh_token，公开客户端即可完成静默续期。</summary>
internal static class GitHubOAuthRefresher
{
    private const int RequestTimeoutSeconds = 30;

    /// <summary>测试注入点：替换 HttpClient（假 Handler），与生产端点解耦。</summary>
    internal static Func<HttpClient>? ClientFactoryForTests { get; set; }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(RequestTimeoutSeconds),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Beacon-Device-Flow");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    /// <summary>token 端点：github.com 用固定地址（api.github.com 是 REST 域，不是 OAuth 域）；
    /// GHES 用同域 /login/oauth/access_token（去掉 /api/v3 前缀）。</summary>
    internal static string TokenEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)
            || !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri))
        {
            return "https://github.com/login/oauth/access_token";
        }
        if (uri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase))
        {
            return "https://github.com/login/oauth/access_token";
        }
        return uri.GetLeftPart(UriPartial.Authority) + "/login/oauth/access_token";
    }

    public static async Task<GitHubOAuthRefreshResult> RefreshAsync(
        string? endpoint,
        string clientId,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(refreshToken))
        {
            return new GitHubOAuthRefreshResult(null, "missing_credentials");
        }

        using var client = ClientFactoryForTests?.Invoke() ?? CreateClient();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId.Trim(),
            ["grant_type"] = GitHubOAuthToken.RefreshGrantType,
            ["refresh_token"] = refreshToken.Trim(),
        });
        try
        {
            using var response = await client
                .PostAsync(TokenEndpoint(endpoint), content, cancellationToken)
                .ConfigureAwait(false);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                // 400 的 error 字段才是「bad_refresh_token 要重新登录」与「temporarily_unavailable
                // 下拍重试」的分界线，不能只回 http_400 把两者混为一谈。
                var error = ReadError(raw);
                return new GitHubOAuthRefreshResult(null,
                    error == "invalid_response" ? $"http_{(int)response.StatusCode}" : error);
            }
            var token = GitHubOAuthToken.ParseResponse(raw, DateTimeOffset.UtcNow);
            return token is null
                ? new GitHubOAuthRefreshResult(null, ReadError(raw))
                : new GitHubOAuthRefreshResult(token, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            // 网络抖动交给调用方保留旧 token，下一拍再试——不把用户踢回登录页。
            return new GitHubOAuthRefreshResult(null, "network_error");
        }
    }

    private static string ReadError(string raw)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var error) && error.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                return error.GetString() ?? "invalid_response";
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // 非 JSON 错误体统一归为 invalid_response
        }
        return "invalid_response";
    }
}
