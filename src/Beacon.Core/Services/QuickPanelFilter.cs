namespace Beacon.Core.Services;

/// <summary>
/// L2 看板来源分组与点击过滤（2026-10-14 用户单①：默认全部 + 可点击过滤 + 当前类目界面可见）。
/// chip 标签与过滤判定同源（纯函数，Linux 可单测）：CI 运行单独成 chip（与 PR 计数区分），
/// 其余按组件类型前缀成组。
/// I18N-SETTINGS-1 批 5a：分组/匹配/AutomationId 用语言无关稳定键 <see cref="SourceKey"/>（小写前缀，
/// CI 特例 "ci"）；显示用 <see cref="SourceLabel"/>（WidgetTypeNames 短名，随语言）——此前键=短名，
/// 中文短名写进 chip-智谱/看板头后缀，切语言即漂移。
/// </summary>
public static class QuickPanelFilter
{
    /// <summary>CI 运行的来源键（github.actions.runs 单独成组，与 PR 计数区分；语言无关）。</summary>
    public const string CiSourceKey = "ci";

    /// <summary>稳定来源键（语言无关）：CI 运行 "ci"，其余取类型前缀小写（未知前缀同样成组）。</summary>
    public static string SourceKey(string widgetType) => widgetType switch
    {
        "github.actions.runs" => CiSourceKey,
        _ => widgetType.Split('.')[0].ToLowerInvariant(),
    };

    /// <summary>来源显示名（随语言；chip 标签/看板头后缀/胶囊预览/时间线来源位用）。</summary>
    public static string SourceLabel(string widgetType) => SourceLabelForKey(SourceKey(widgetType));

    /// <summary>按稳定键反查显示名（分组后只剩键的场合：看板卡/胶囊预览/过滤态头后缀）。</summary>
    public static string SourceLabelForKey(string sourceKey)
        => sourceKey == CiSourceKey ? "CI" : WidgetTypeNames.Of(sourceKey);

    /// <summary>过滤判定：<c>null</c> = 全部（默认态）；否则只看该来源（按稳定键比）。</summary>
    public static bool Matches(string? activeSource, string widgetType)
        => activeSource is null || SourceKey(widgetType) == activeSource;
}
