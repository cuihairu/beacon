using System.Text.Json;
using Beacon.Core.Abstractions;
using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Connections;

/// <summary>HTTP Widget 类型元数据（positioning P0 #3 + 验收反馈额度卡）：驱动 Settings 向导与 L0 准入。</summary>
public static class HttpWidgetDescriptors
{
    public const string StatusType = "http.status";
    public const string QuotaType = "http.quota";

    public static WidgetTypeDescriptor Status { get; } = new()
    {
        Type = StatusType,

        PinSupported = true,
        DataKinds = DisplayTemplateKinds.StatusOnly, // SET-UX-05：纯状态型（状态词映射读数，无百分比）
        SuggestedTier = RefreshTiers.Ci,
        Fields =
        [
            new WidgetFieldDescriptor("label", "http.status.label", PlaceholderKey: "http.status.label"),
            new WidgetFieldDescriptor("icon", "http.status.icon", PlaceholderKey: "http.status.icon", Choices: BrandIcons.PickerKeys),
            new WidgetFieldDescriptor("status_path", "http.status.status_path", Required: true, PlaceholderKey: "http.status.status_path"),
            new WidgetFieldDescriptor("summary_path", "http.status.summary_path", PlaceholderKey: "http.status.summary_path"),
            new WidgetFieldDescriptor("url_path", "http.status.url_path", PlaceholderKey: "http.status.url_path"),
            new WidgetFieldDescriptor("success_values", "http.status.success_values", PlaceholderKey: "http.status.success_values"),
            new WidgetFieldDescriptor("warning_values", "http.status.warning_values", PlaceholderKey: "http.status.warning_values"),
            new WidgetFieldDescriptor("error_values", "http.status.error_values", PlaceholderKey: "http.status.error_values"),
        ],
    };

    public static WidgetTypeDescriptor Quota { get; } = new()
    {
        Type = QuotaType,
        DataKinds = DisplayTemplateKinds.ProgressOnly, // 类型级能力：产百分比（评审 P1 语义描述）

        PinSupported = true,
        FloatingOptIn = true, // 数值/额度类：设置「数量悬浮窗」开关放行（默认开，2026-10-11 用户令）
        SuggestedTier = RefreshTiers.Ci,
        Fields =
        [
            new WidgetFieldDescriptor("label", "http.quota.label", PlaceholderKey: "http.quota.label"),
            new WidgetFieldDescriptor("icon", "http.quota.icon", PlaceholderKey: "http.quota.icon", Choices: BrandIcons.PickerKeys),
            new WidgetFieldDescriptor("total_path", "http.quota.total_path", Required: true, PlaceholderKey: "http.quota.total_path"),
            new WidgetFieldDescriptor("used_path", "http.quota.used_path", PlaceholderKey: "http.quota.used_path"),
            new WidgetFieldDescriptor("remaining_path", "http.quota.remaining_path", PlaceholderKey: "http.quota.remaining_path"),
            new WidgetFieldDescriptor("reset_path", "http.quota.reset_path", PlaceholderKey: "http.quota.reset_path"),
            new WidgetFieldDescriptor("unit", "http.quota.unit", PlaceholderKey: "http.quota.unit"),
            new WidgetFieldDescriptor("warn_percent", "http.quota.warn_percent", PlaceholderKey: "http.quota.warn_percent"),
            new WidgetFieldDescriptor("error_percent", "http.quota.error_percent", PlaceholderKey: "http.quota.error_percent"),
        ],
    };

    public static IReadOnlyList<WidgetTypeDescriptor> All { get; } = [Status, Quota];
}

/// <summary>
/// http.status（positioning P0 #3 Generic HTTP）：任意局域网/内部 HTTP JSON 接口 → 统一状态。
/// 状态词→级别映射全部可配（widget.Config 逗号分隔词表），默认口径取 positioning.md §3：
/// running/building → Warning，success/ok → Success，failed/error → Error；空/未知词 → Warning（宁报勿漏）。
/// </summary>
public sealed class HttpStatusProvider : IWidgetProvider
{
    private readonly HttpClient? _client; // null = 共享池（生产路径）；测试注入伪造 handler

    public HttpStatusProvider() { }

    public HttpStatusProvider(HttpMessageHandler handler) => _client = HttpEndpoint.Create(handler);

    public WidgetTypeDescriptor Descriptor => HttpWidgetDescriptors.Status;

    public async Task<WidgetState?> GetStateAsync(
        WidgetConfig widget,
        ConnectionConfig connection,
        ConnectionContext context,
        CancellationToken cancellationToken)
    {
        var body = await HttpEndpoint.FetchAsync(_client, connection, context, cancellationToken).ConfigureAwait(false);

        // 数据提取键走生效配置视图（dsl_path 未配 = widget.Config 原样，行为零变化）
        var config = ProviderDsl.EffectiveConfig(widget, connection);
        string? status, summary, url;
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            status = HttpJsonPath.Select(root, config.GetValueOrDefault("status_path") ?? "$.status");
            summary = HttpJsonPath.Select(root, config.GetValueOrDefault("summary_path"));
            url = HttpJsonPath.Select(root, config.GetValueOrDefault("url_path"));
        }
        catch (JsonException exception)
        {
            throw new ConnectionException(string.Format(UiStrings.Get("conn.err.http.status_bad_json"), exception.Message), ConnectionHealthState.Degraded, exception);
        }

        var (lifecycle, severity) = MapStatus(status, SuccessValues(widget, connection), WarningValues(widget, connection), ErrorValues(widget, connection));
        var label = widget.Config.GetValueOrDefault("label");
        return new WidgetState
        {
            WidgetId = widget.Id,
            WidgetType = Descriptor.Type,
            ConnectionId = connection.Id,
            Severity = severity,
            Lifecycle = lifecycle,
            Progress = null, // 状态灯语义，无进度百分比
            Summary = label is { Length: > 0 }
                ? summary is { Length: > 0 } ? $"{label} · {summary}" : $"{label} · {status ?? "unknown"}"
                : summary is { Length: > 0 } ? summary : $"HTTP · {status ?? "unknown"}",
            DetailUrl = url,
            Payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["status"] = status ?? "",
                ["endpoint"] = connection.Endpoint ?? "",
            },
            FetchedAt = DateTimeOffset.UtcNow,
        };
    }

    internal static HashSet<string> SuccessValues(WidgetConfig widget, ConnectionConfig connection)
        => Words(ProviderDsl.EffectiveConfig(widget, connection), "success_values", "success,ok,done,passed,healthy,finished");

    internal static HashSet<string> WarningValues(WidgetConfig widget, ConnectionConfig connection)
        => Words(ProviderDsl.EffectiveConfig(widget, connection), "warning_values", "running,building,pending,queued,in_progress,deploying,starting");

    internal static HashSet<string> ErrorValues(WidgetConfig widget, ConnectionConfig connection)
        => Words(ProviderDsl.EffectiveConfig(widget, connection), "error_values", "failed,failure,error,critical,broken");

    private static HashSet<string> Words(IReadOnlyDictionary<string, string> config, string key, string fallback)
    {
        var raw = config.GetValueOrDefault(key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = fallback;
        }
        return [.. raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(w => w.ToLowerInvariant())];
    }

    /// <summary>状态词→生命周期/级别（表驱动纯函数供单测）。错误词优先判定（fail-loud）。</summary>
    internal static (LifecycleState Lifecycle, Severity Severity) MapStatus(string? status, HashSet<string> success, HashSet<string> warning, HashSet<string> error)
    {
        var key = status?.Trim().ToLowerInvariant() ?? "";
        if (key.Length > 0)
        {
            if (error.Contains(key))
            {
                return (LifecycleState.Failed, Severity.Error);
            }
            if (warning.Contains(key))
            {
                return (LifecycleState.Running, Severity.Warning);
            }
            if (success.Contains(key))
            {
                return (LifecycleState.Success, Severity.Success);
            }
        }
        return (LifecycleState.Unknown, Severity.Warning);
    }
}
