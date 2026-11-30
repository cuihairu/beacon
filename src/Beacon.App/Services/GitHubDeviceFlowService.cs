using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Beacon.Core.Services;

namespace Beacon.App.Services;

/// <summary>GitHub OAuth Device Flow 客户端（BEACON-OAUTH-001）：device/code → 轮询 access_token。
/// client_id 为 Beacon 自有 OAuth App（公开应用，user-to-server token 不需审核）；client_secret
/// 不落仓库——Device Flow 公开客户端不需要 secret。状态映射走 Core 纯函数 DeviceFlowStateMachine。</summary>
internal sealed class GitHubDeviceFlowService
{
    /// <summary>Beacon 自有 OAuth App 的 client_id（GitHub 后台注册，Settings → Developer settings）。
    /// 未配置时向导给出明确指引而不是拿空 id 打 GitHub 拿 404。</summary>
    public static string ClientId =>
        Environment.GetEnvironmentVariable("BEACON_GITHUB_CLIENT_ID") is { Length: > 0 } id ? id : "";

    private const string DeviceCodeUrl = "https://github.com/login/device/code";
    private const string AccessTokenUrl = "https://github.com/login/oauth/access_token";
    private const string Scope = "repo read:org";
    private const int RequestTimeoutSeconds = 30;

    public sealed record DeviceCodeResult(string DeviceCode, string UserCode, string VerificationUri, int Interval, int ExpiresIn);

    public sealed record PollResult(DeviceFlowState State, string? AccessToken, string? ErrorDescription);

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

    /// <summary>第一步：申请 device_code + user_code。GitHub 该端点错误也以 JSON 返回（error 字段）。</summary>
    public static async Task<DeviceCodeResult> RequestDeviceCodeAsync(CancellationToken cancellationToken)
    {
        if (ClientId.Length == 0)
        {
            throw new InvalidOperationException("未配置 GitHub OAuth client_id（环境变量 BEACON_GITHUB_CLIENT_ID）——见 docs/configuration.md GitHub 登录节。");
        }
        using var client = CreateClient();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["scope"] = Scope,
        });
        using var response = await client.PostAsync(DeviceCodeUrl, content, cancellationToken).ConfigureAwait(false);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var error = payload.TryGetProperty("error_description", out var desc) ? desc.GetString() : $"HTTP {(int)response.StatusCode}";
            throw new InvalidOperationException($"GitHub device/code 失败：{error}");
        }
        return new DeviceCodeResult(
            payload.GetProperty("device_code").GetString()!,
            payload.GetProperty("user_code").GetString()!,
            payload.GetProperty("verification_uri").GetString()!,
            payload.TryGetProperty("interval", out var interval) ? interval.GetInt32() : 5,
            payload.TryGetProperty("expires_in", out var expires) ? expires.GetInt32() : 900);
    }

    /// <summary>第二步：单发轮询 access_token（interval/退避由调用方循环控制）。</summary>
    public static async Task<PollResult> PollOnceAsync(string deviceCode, CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["device_code"] = deviceCode,
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code",
        });
        using var response = await client.PostAsync(AccessTokenUrl, content, cancellationToken).ConfigureAwait(false);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
        var token = payload.TryGetProperty("access_token", out var t) ? t.GetString() : null;
        var error = payload.TryGetProperty("error", out var e) ? e.GetString() : null;
        var description = payload.TryGetProperty("error_description", out var d) ? d.GetString() : null;
        var state = DeviceFlowStateMachine.Parse(response.IsSuccessStatusCode, error, token is { Length: > 0 });
        return new PollResult(state, token, description);
    }

    /// <summary>轮询循环：按 interval 等待 + slow_down 加 5s + expires_in 到期即停。返回终态结果。
    /// 取消/到期返回相应状态而不是异常——向导按状态出文案。</summary>
    public static async Task<PollResult> PollUntilDoneAsync(DeviceCodeResult code, CancellationToken cancellationToken)
    {
        var interval = code.Interval;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(code.ExpiresIn);
        while (DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(interval), cancellationToken).ConfigureAwait(false);
            PollResult result;
            try
            {
                result = await PollOnceAsync(code.DeviceCode, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) // 单次网络抖动不终止整个授权窗
            {
                result = new PollResult(DeviceFlowState.Pending, null, exception.Message);
            }
            if (result.State == DeviceFlowState.Pending)
            {
                continue;
            }
            if (result.State == DeviceFlowState.SlowDown)
            {
                interval = DeviceFlowStateMachine.NextInterval(interval, DeviceFlowState.SlowDown);
                continue;
            }
            return result;
        }
        return new PollResult(DeviceFlowState.Expired, null, "device_code 已过期");
    }

    /// <summary>登录成功后拉取账号最近仓库（repo 字段下拉数据源；按 pushed 排序，前 100）。</summary>
    public static async Task<IReadOnlyList<string>> ListRecentReposAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.GetAsync("https://api.github.com/user/repos?per_page=100&sort=pushed&affiliation=owner,collaborator,organization_member", cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
        var repos = new List<string>();
        foreach (var item in payload.EnumerateArray())
        {
            if (item.TryGetProperty("full_name", out var name) && name.GetString() is { Length: > 0 } fullName)
            {
                repos.Add(fullName);
            }
        }
        return repos;
    }
}
