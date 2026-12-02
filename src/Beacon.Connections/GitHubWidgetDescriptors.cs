using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Connections;

/// <summary>GitHub Widget 类型元数据注册表（B-304）：驱动 Settings 向导与 L0 准入。
/// 新增 Provider 只需在此追加描述符——Core 零改动（开闭性）。</summary>
public static class GitHubWidgetDescriptors
{
    public const string PullRequestsType = "github.pull_requests";
    public const string ActionsRunsType = "github.actions.runs";

    public static WidgetTypeDescriptor PullRequests { get; } = new()
    {
        Type = PullRequestsType,

        PinSupported = true,
        DataKinds = DisplayTemplateKinds.StatusOnly, // SET-UX-05：纯状态型（PR 列表读数，无百分比）
        SuggestedTier = RefreshTiers.Pr,
        Fields =
        [
            new WidgetFieldDescriptor("repo", "github.pull_requests.repo", Required: true, PlaceholderKey: "github.pull_requests.repo"),
            new WidgetFieldDescriptor("warnOnReviewRequested", "github.pull_requests.warnOnReviewRequested", PlaceholderKey: "github.pull_requests.warnOnReviewRequested"),
            new WidgetFieldDescriptor("warnOnRedCi", "github.pull_requests.warnOnRedCi", PlaceholderKey: "github.pull_requests.warnOnRedCi"),
        ],
    };

    public static WidgetTypeDescriptor ActionsRuns { get; } = new()
    {
        Type = ActionsRunsType,

        PinSupported = true,
        DataKinds = DisplayTemplateKinds.StatusOnly, // SET-UX-05：纯状态型（构建结果读数，无百分比）
        SuggestedTier = RefreshTiers.Ci,
        Fields =
        [
            new WidgetFieldDescriptor("repo", "github.actions.runs.repo", Required: true, PlaceholderKey: "github.actions.runs.repo"),
            new WidgetFieldDescriptor("workflow", "github.actions.runs.workflow", Required: true, PlaceholderKey: "github.actions.runs.workflow"),
            new WidgetFieldDescriptor("branch", "github.actions.runs.branch", PlaceholderKey: "github.actions.runs.branch"),
        ],
    };

    public static IReadOnlyList<WidgetTypeDescriptor> All { get; } = [PullRequests, ActionsRuns];
}
