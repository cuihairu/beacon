namespace Beacon.Core.Services;

/// <summary>
/// 某组件类型的动作能力（向导步骤③显隐源，WIZARD-3STEP-1）。
/// </summary>
/// <param name="WidgetType">组件类型标识（WidgetConfig.Type）。</param>
/// <param name="BuiltIn">详情窗随状态直出的内置按钮键（无需配置；UiStrings 按键取词）。</param>
/// <param name="Configurable">自定义动作库里对该类型有意义的执行器种类（ActionConfig.Type）。</param>
public sealed record WidgetActionCapability(
    string WidgetType,
    IReadOnlyList<string> BuiltIn,
    IReadOnlyList<string> Configurable)
{
    /// <summary>两步组件（额度/余额/本机资源等纯读数面）：步骤③折叠为「无可用动作」。</summary>
    public bool IsTwoStep => Configurable.Count == 0;
}

/// <summary>
/// 组件类型 → 动作能力目录。三步向导里步骤③只对「有可执行语义」的类型展开：
/// 离散状态与执行生命周期（GitHub Actions/PR、Jenkins 构建）、事件流（Herald）、任意状态接口（HTTP）
/// 可挂触发类动作；额度/余额/模型目录/本机会话统计等读数面是两步组件。
/// 与 DetailWindow 内置按钮（run_id → 重试/取消）及 ActionVisibility 作用域过滤同口径。
/// 纯函数、无 IO。
/// </summary>
public static class WidgetActionCatalog
{
    /// <summary>与 Connections.GitHubWidgetDescriptors.ActionsRunsType 同值（Core 不引用 Connections，QuickPanelFilter 同例）。</summary>
    public const string ActionsRunsType = "github.actions.runs";
    public const string WorkflowDispatchType = "gh.workflow_dispatch";

    public const string RetryFailedJobsKey = "builtin.retryFailedJobs";
    public const string CancelRunKey = "builtin.cancelRun";

    private static readonly string[] GenericTypes = ["http", "webhook", "local.command", "open.url"];
    private static readonly string[] GitHubTypes = [WorkflowDispatchType, .. GenericTypes];
    private static readonly string[] ActionsRunsBuiltIn = [RetryFailedJobsKey, CancelRunKey];

    private static readonly string[] ActionCapablePrefixes = ["github.", "jenkins.", "herald.", "http."];

    public static WidgetActionCapability Of(string widgetType)
    {
        if (!HasActions(widgetType))
        {
            return new WidgetActionCapability(widgetType, [], []);
        }
        var configurable = widgetType.StartsWith("github.", StringComparison.Ordinal) ? GitHubTypes : GenericTypes;
        var builtIn = string.Equals(widgetType, ActionsRunsType, StringComparison.Ordinal) ? ActionsRunsBuiltIn : [];
        return new WidgetActionCapability(widgetType, builtIn, configurable);
    }

    /// <summary>前缀按序数精确匹配（大小写敏感：类型标识全小写是仓内约定）。</summary>
    public static bool HasActions(string widgetType)
        => ActionCapablePrefixes.Any(prefix => widgetType.StartsWith(prefix, StringComparison.Ordinal));
}
