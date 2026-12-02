using Beacon.Core.Services;

namespace Beacon.Core.Models;

/// <summary>
/// 组件字段元数据：LabelKey/PlaceholderKey 是稳定键（批 5b），显示文本经 UiStrings 随语言，
/// 记录身份（Key/LabelKey）不随语言变。Choices 非空 = 下拉选择（固定候选集，如内置图标键）；
/// 空 = 自由文本。仅 UI 元数据，不落盘。
/// </summary>
public sealed record WidgetFieldDescriptor(
    string Key,
    string LabelKey,
    bool Required = false,
    string? PlaceholderKey = null,
    IReadOnlyList<string>? Choices = null)
{
    /// <summary>字段标签随语言；未登记键退键本身。</summary>
    public string DisplayName => UiStrings.WidgetFieldLabel(LabelKey);

    /// <summary>占位随语言；未设（PlaceholderKey=null）保持 null，App 侧保留 ?? 兜底。</summary>
    public string? Placeholder => PlaceholderKey is null ? null : UiStrings.WidgetFieldPlaceholder(PlaceholderKey);
}

/// <summary>Widget 类型元数据：驱动 Settings 向导与 L0 准入（pinSupported，RFC §6.2.5）。</summary>
public sealed record WidgetTypeDescriptor
{
    public required string Type { get; init; }
    /// <summary>显示名随语言（UiStrings 按 Type 取词，批 5b）；未登记类型退类型 Id。</summary>
    public string DisplayName => UiStrings.WidgetTypeDisplayName(Type);
    /// <summary>变化敏感内容才可钉到桌面：CI 灯/PR 数/构建进度/Agent 状态。</summary>
    public bool PinSupported { get; init; }
    /// <summary>
    /// 信息密度够才配独立悬浮窗（趋势图/状态灯组）；数值/额度类默认 false——
    /// 产品拍板：纯数量 32 DIP 悬浮框无信息增益，钉选只进宿主面板。
    /// </summary>
    public bool FloatingSupported { get; init; }
    /// <summary>数值/额度类悬浮 opt-in 标记：FloatingSupported=false 但可经设置「数量悬浮窗」开关放行
    /// （拍板 2026-10-08 改可配置；2026-10-11 用户令默认翻转开；信息密集组件不受该开关约束）。</summary>
    public bool FloatingOptIn { get; init; }
    public string SuggestedTier { get; init; } = RefreshTiers.Default;
    public IReadOnlyList<WidgetFieldDescriptor> Fields { get; init; } = [];
    /// <summary>语义数据能力（2026-10-22 评审 P1 语义描述）：类型稳定声明的输出数据种类
    /// （"progress" 百分比等），与当前值无关——空状态/离线也要按能力列展示样式，不把
    /// 「这次没值」等同「不支持进度」（评审 G06）。DisplayTemplates 按此判断兼容性。</summary>
    public IReadOnlySet<string> DataKinds { get; init; } = DisplayTemplateKinds.None;
}
