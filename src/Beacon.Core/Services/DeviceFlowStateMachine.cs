namespace Beacon.Core.Services;

/// <summary>GitHub OAuth Device Flow 状态（BEACON-OAUTH-001）。纯状态机：网络 I/O 由 App 侧
/// 向导驱动，本类只把 GitHub 的轮询响应映射为下一步动作，便于单测覆盖全部分支。</summary>
public enum DeviceFlowState
{
    /// <summary>已拿到 device_code/user_code/verification_uri，等待用户在浏览器授权。</summary>
    Pending,

    /// <summary>GitHub 要求放慢（slow_down）：轮询间隔 +5s。</summary>
    SlowDown,

    /// <summary>用户授权成功，携带 access_token。</summary>
    Succeeded,

    /// <summary>用户拒绝授权（access_denied）。</summary>
    Denied,

    /// <summary>device_code 过期（expired_token）：需重新发起。</summary>
    Expired,

    /// <summary>其他错误（unsupported_grant_type 等）。</summary>
    Failed,
}

/// <summary>Device Flow 轮询状态机（纯函数）。轮询响应格式见
/// https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/authorizing-oauth-apps
/// （authorization_pending / slow_down / access_denied / expired_token / success 五分支）。</summary>
public static class DeviceFlowStateMachine
{
    /// <summary>slow_down 时默认在 interval 基础上加的秒数。</summary>
    public const int SlowDownIncrementSeconds = 5;

    /// <summary>解析 token 端点的轮询响应，决定下一步。</summary>
    /// <param name="isSuccess">HTTP 2xx。</param>
    /// <param name="error">响应 error 字段（成功时为空）。</param>
    /// <param name="hasToken">响应是否含非空 access_token。</param>
    public static DeviceFlowState Parse(bool isSuccess, string? error, bool hasToken)
    {
        if (isSuccess && hasToken)
        {
            return DeviceFlowState.Succeeded;
        }
        return error switch
        {
            "authorization_pending" => DeviceFlowState.Pending,
            "slow_down" => DeviceFlowState.SlowDown,
            "access_denied" => DeviceFlowState.Denied,
            "expired_token" => DeviceFlowState.Expired,
            _ => DeviceFlowState.Failed, // 含端点 200 却无 token 的异常体
        };
    }

    /// <summary>轮询间隔调整：slow_down 加 5s，其余保持原值。</summary>
    public static int NextInterval(int current, DeviceFlowState state) => state switch
    {
        DeviceFlowState.SlowDown => current + SlowDownIncrementSeconds,
        _ => current,
    };

    /// <summary>refresh_token 换票失败时，哪些 GitHub 错误码意味着「刷新凭据已失效，必须重新登录」。
    /// 其余（temporarily_unavailable / 网络抖动）保留旧 access token 并交给下一拍重试，
    /// 不把用户踢回登录页——否则一次 GitHub 抖动就要重新授权，非常不人性化。</summary>
    public static bool IsReauthRequiredError(string? error)
        => error is "bad_refresh_token" or "invalid_grant" or "invalid_client"
            or "unauthorized_client" or "unsupported_grant_type";
}
