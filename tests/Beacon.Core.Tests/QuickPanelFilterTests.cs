using Beacon.Core.Selectors;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>2026-10-14 用户单①：看板来源分组键与点击过滤判定（chip 标签与过滤同源）。
/// I18N-SETTINGS-1 批 5a：键改语言无关稳定键（小写前缀 / CI 特例 "ci"），显示名另走 SourceLabel 随语言。</summary>
[Collection("UiStrings")]
public sealed class QuickPanelFilterTests : IDisposable
{
    public QuickPanelFilterTests() => UiStrings.SetLanguage("en"); // 每例归位：静态状态不跨例漂移

    public void Dispose() => UiStrings.SetLanguage("en");

    [Theory]
    [InlineData("github.actions.runs", "ci")] // CI 运行单独成 chip（与 PR 计数区分）
    [InlineData("github.pull_requests", "github")]
    [InlineData("bigmodel.usage", "bigmodel")]
    [InlineData("machine.cpu", "machine")]
    [InlineData("ark.usage", "ark")]
    [InlineData("BIGMODEL.USAGE", "bigmodel")] // 前缀大小写不敏感
    public void SourceKey_maps_by_type_prefix(string widgetType, string expected)
    {
        Assert.Equal(expected, QuickPanelFilter.SourceKey(widgetType));
    }

    [Fact]
    public void SourceKey_unknown_type_falls_back_to_prefix()
    {
        // 未知前缀同样按前缀成组（不抛、不串组）；显示名退类型尾段见 SourceLabel 用例
        Assert.Equal("vendor", QuickPanelFilter.SourceKey("vendor.custom.quota"));
    }

    [Fact]
    public void SourceKey_is_language_neutral()
    {
        // 键进 AutomationId（chip-{key}）与过滤态，切语言不得漂移
        UiStrings.SetLanguage("zh");
        Assert.Equal("bigmodel", QuickPanelFilter.SourceKey("bigmodel.usage"));
        Assert.Equal("ci", QuickPanelFilter.SourceKey("github.actions.runs"));
    }

    [Fact]
    public void SourceLabel_follows_language_and_ci_stays_neutral()
    {
        Assert.Equal("CI", QuickPanelFilter.SourceLabel("github.actions.runs"));
        Assert.Equal("Zhipu", QuickPanelFilter.SourceLabel("bigmodel.usage"));
        Assert.Equal("Zhipu", QuickPanelFilter.SourceLabelForKey("bigmodel")); // 分组后只剩键的反查口径一致
        Assert.Equal("vendor", QuickPanelFilter.SourceLabel("vendor.custom.quota")); // 未知前缀：按前缀成组，标签退前缀本身（不抛）
        UiStrings.SetLanguage("zh");
        Assert.Equal("CI", QuickPanelFilter.SourceLabel("github.actions.runs"));
        Assert.Equal("智谱", QuickPanelFilter.SourceLabel("bigmodel.usage"));
        Assert.Equal("智谱", QuickPanelFilter.SourceLabelForKey("bigmodel"));
    }

    [Fact]
    public void Null_source_matches_all()
    {
        Assert.True(QuickPanelFilter.Matches(null, "github.actions.runs"));
        Assert.True(QuickPanelFilter.Matches(null, "bigmodel.usage"));
    }

    [Fact]
    public void Active_source_filters_other_types_out()
    {
        Assert.True(QuickPanelFilter.Matches("ci", "github.actions.runs"));
        Assert.False(QuickPanelFilter.Matches("ci", "github.pull_requests"));
        Assert.False(QuickPanelFilter.Matches("ci", "bigmodel.usage"));
        Assert.True(QuickPanelFilter.Matches("bigmodel", "bigmodel.usage"));
    }

    [Fact]
    public void SourceKey_matches_chip_filter_source()
    {
        // 同一映射服务 chip 过滤与判定：拿 "ci" 过滤时，actions.runs 必命中、pull_requests 必排除
        Assert.Equal(
            QuickPanelFilter.Matches("ci", "github.actions.runs"),
            QuickPanelFilter.SourceKey("github.actions.runs") == "ci");
    }
}
