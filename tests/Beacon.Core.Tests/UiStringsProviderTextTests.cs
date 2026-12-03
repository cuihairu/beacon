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
    public void ProviderCapabilities_MatchImplementation()
    {
        // (a) 能力 token 与真实实现对齐：断言稳定 token，不再逐 provider 硬编码长句。
        var jenkins = ProviderCapabilities.Of("jenkins");
        Assert.Contains("build-status", jenkins.ReadsTokens);
        Assert.DoesNotContain("progress", jenkins.ReadsTokens); // 无构建进度百分比
        Assert.Contains("exhaustion-only", ProviderCapabilities.Of("qwen").ReadsTokens);
        Assert.Contains("private-feed-token", ProviderCapabilities.Of("herald").ReadsTokens);
        Assert.Equal("console-cookie", ProviderCapabilities.Of("mimo").CredentialKind);
        Assert.Equal(4, ProviderCapabilities.Of("mimo").FallbackTiers.Count);
        Assert.Contains("litellm-gateway", ProviderCapabilities.Of("mimo").FallbackTiers);
        Assert.Equal(4, ProviderCapabilities.Of("qwen").FallbackTiers.Count);
        Assert.DoesNotContain("Jenkins build dispatch", UiStrings.PageActionsOriginActiveDesc);

        // (b) 派生文案由 token 片段拼出，片段双语齐全且已登记 provider 的文案确实包含它们。
        foreach (var key in new[]
        {
            "capability.reads.build-status", "capability.reads.exhaustion-only",
            "capability.reads.plan-windows", "capability.reads.key-or-cookie",
            "capability.reads.private-feed-token", "capability.credential.console-cookie",
            "capability.fallback.litellm-gateway",
        })
        {
            Assert.False(string.IsNullOrWhiteSpace(UiStrings.Get(key)), key);
        }
        Assert.Contains(UiStrings.Get("capability.reads.build-status"), UiStrings.ProviderReadsText("jenkins"));
        Assert.Contains(UiStrings.Get("capability.reads.exhaustion-only"), UiStrings.ProviderReadsText("qwen"));
        Assert.Contains(UiStrings.Get("capability.reads.plan-windows"), UiStrings.ProviderReadsText("kimi"));
        Assert.Contains(UiStrings.Get("capability.fallback.litellm-gateway"), UiStrings.ProviderReadsText("mimo"));
        Assert.Contains(UiStrings.Get("capability.credential.console-cookie"), UiStrings.ProviderReadsText("mimo"));
        // 派生短句仍覆盖原测试钉过的所有关键词（能力关键词随 token 片段走，不再逐 provider 复制长句）
        Assert.Contains("no build progress percentage", UiStrings.ProviderReadsText("jenkins"));
        Assert.Contains("exhaustion-only", UiStrings.ProviderReadsText("qwen"));
        Assert.Contains("plan", UiStrings.ProviderReadsText("kimi"));
        Assert.Contains("Cookie", UiStrings.ProviderReadsText("kimi"));
        Assert.Contains("LiteLLM", UiStrings.ProviderReadsText("mimo"));
        Assert.Contains("Cookie", UiStrings.ProviderReadsText("mimo"));

        UiStrings.SetLanguage("zh");
        Assert.Contains(UiStrings.Get("capability.reads.build-status"), UiStrings.ProviderReadsText("jenkins"));
        Assert.Contains(UiStrings.Get("capability.reads.exhaustion-only"), UiStrings.ProviderReadsText("qwen"));
        Assert.Contains(UiStrings.Get("capability.reads.plan-windows"), UiStrings.ProviderReadsText("kimi"));
        Assert.Contains(UiStrings.Get("capability.reads.private-feed-token"), UiStrings.ProviderReadsText("herald"));
        Assert.Contains(UiStrings.Get("capability.fallback.litellm-gateway"), UiStrings.ProviderReadsText("mimo"));
        Assert.Contains("无构建进度百分比", UiStrings.ProviderReadsText("jenkins"));
        Assert.Contains("仅判耗尽", UiStrings.ProviderReadsText("qwen"));
        Assert.Contains("套餐窗", UiStrings.ProviderReadsText("kimi"));
        Assert.Contains("LiteLLM", UiStrings.ProviderReadsText("mimo"));
        Assert.Contains("私密 feed 令牌", UiStrings.ProviderReadsText("herald"));
        Assert.DoesNotContain("Jenkins 触发打包", UiStrings.PageActionsOriginActiveDesc);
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
