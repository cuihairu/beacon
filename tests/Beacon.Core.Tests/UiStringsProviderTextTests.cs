using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>设置页存量硬编码迁移批 1：Provider 页/组件向导文案经 UiStrings 取词——未登记类型退默认句、
/// 按语言解析、格式化槽位双语保留。与 UiStringsTests 同集合串行（语言是静态全局量）。</summary>
[Collection("UiStrings")]
public sealed class UiStringsProviderTextTests
{
    public UiStringsProviderTextTests()
    {
        UiStrings.SetLanguage("en"); // 每例归位：静态状态不跨例漂移
    }

    [Fact]
    public void ProviderTexts_FallBackToDefaultSentenceForUnregisteredType()
    {
        Assert.Equal(UiStrings.Get("provider.reads.default"), UiStrings.ProviderReadsText("nope"));
        Assert.Equal(UiStrings.Get("provider.empty.default"), UiStrings.ProviderEmptyHintText("nope"));
        Assert.DoesNotContain("provider.reads.", UiStrings.ProviderReadsText("nope"));
    }

    [Fact]
    public void ProviderTexts_RegisteredTypeResolvesPerLanguage()
    {
        Assert.StartsWith("Reads:", UiStrings.ProviderReadsText("github"));
        Assert.StartsWith("No connection yet", UiStrings.ProviderEmptyHintText("github"));
        Assert.StartsWith("No connection needed", UiStrings.ProviderEmptyHintText("claude"));
        UiStrings.SetLanguage("zh");
        Assert.StartsWith("能读到", UiStrings.ProviderReadsText("github"));
        Assert.StartsWith("尚无连接", UiStrings.ProviderEmptyHintText("github"));
        Assert.StartsWith("无需连接配置", UiStrings.ProviderEmptyHintText("machine"));
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void FormattedWidgetStrings_KeepSlotsPerLanguage()
    {
        Assert.Equal("✗ repo is required.", UiStrings.WidgetErrFieldRequired("repo"));
        Assert.Equal(" · cooldown 5 min", UiStrings.RulesCooldown(5.4));
        Assert.Equal("pr · 60 s (PR polling)", UiStrings.WidgetTierLabel("pr"));
        Assert.Equal("Follow refresh tier", UiStrings.WidgetIntervalInherit);
        Assert.Equal(" · override #fff", UiStrings.WidgetRowColorOverride("#fff"));
        Assert.Equal("2 connections · 3 widgets", UiStrings.ProviderStatusSummary("running", 2, 3)["running · ".Length..]);
        UiStrings.SetLanguage("zh");
        Assert.Equal("✗ repo 为必填。", UiStrings.WidgetErrFieldRequired("repo"));
        Assert.Equal(" · 冷却 5min", UiStrings.RulesCooldown(5.4));
        Assert.Equal("2 连接 · 3 组件", UiStrings.ProviderStatusSummary("运行中", 2, 3)["运行中 · ".Length..]);
        UiStrings.SetLanguage("en"); // 收尾复位
    }
}
