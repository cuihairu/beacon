using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>设置页存量硬编码迁移批 2：连接编辑器框头/保存与测试反馈/状态 chip 文案经 UiStrings 取词——
/// 未登记类型退默认句、按语言解析、格式化槽位双语保留。与 UiStringsTests 同集合串行（语言是静态全局量）。</summary>
[Collection("UiStrings")]
public sealed class UiStringsConnectionTextTests
{
    public UiStringsConnectionTextTests()
    {
        UiStrings.SetLanguage("en"); // 每例归位：静态状态不跨例漂移
    }

    [Fact]
    public void Headers_FallBackToDefaultSentenceForUnregisteredOrLockedOutType()
    {
        Assert.Equal(UiStrings.Get("conn.endpoint.default"), UiStrings.ConnEndpointHeaderText("nope"));
        Assert.Equal(UiStrings.Get("conn.endpoint.default"), UiStrings.ConnEndpointHeaderText(null));
        Assert.Equal(UiStrings.Get("conn.token.default"), UiStrings.ConnTokenHeaderText("nope"));
        Assert.DoesNotContain("conn.endpoint.", UiStrings.ConnEndpointHeaderText("nope"));
        Assert.DoesNotContain("conn.token.", UiStrings.ConnTokenHeaderText("nope"));
    }

    [Fact]
    public void Headers_RegisteredTypeResolvesPerLanguage()
    {
        Assert.StartsWith("Session directory", UiStrings.ConnEndpointHeaderText("claude"));
        Assert.StartsWith("PAT (", UiStrings.ConnTokenHeaderText("github"));
        Assert.Equal("No credentials needed (leave blank)", UiStrings.ConnTokenHeaderText("machine"));
        UiStrings.SetLanguage("zh");
        Assert.StartsWith("会话目录", UiStrings.ConnEndpointHeaderText("codex"));
        Assert.Equal("无需凭据（留空）", UiStrings.ConnTokenHeaderText("claude"));
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void ConnectionTypeLabels_AreHumanReadableAndFallBackToRawKey()
    {
        Assert.Equal("Zhipu GLM", UiStrings.ConnTypeLabel("bigmodel"));
        Assert.Equal("Windows machine", UiStrings.ConnTypeLabel("machine"));
        Assert.Equal("nope", UiStrings.ConnTypeLabel("nope")); // 未登记类型仍原样，不露缺失键
        UiStrings.SetLanguage("zh");
        Assert.Equal("智谱 GLM", UiStrings.ConnTypeLabel("bigmodel"));
        Assert.Equal("本 Windows 机器", UiStrings.ConnTypeLabel("machine"));
        Assert.Equal("nope", UiStrings.ConnTypeLabel("nope"));
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void CredentialHints_DistinguishKimiAndMiMoCookiePaths()
    {
        Assert.DoesNotContain("official usage API", UiStrings.ConnEndpointHeaderText("kimi"));
        Assert.Contains("Cookie", UiStrings.ConnTokenHeaderText("kimi"));
        Assert.Contains("Cookie", UiStrings.ConnTokenHeaderText("mimo"));
        Assert.Contains("herald:feed", UiStrings.ConnHeraldFeedTokenHint);
        UiStrings.SetLanguage("zh");
        Assert.DoesNotContain("官方用量接口", UiStrings.ConnEndpointHeaderText("kimi"));
        Assert.Contains("Cookie", UiStrings.ConnTokenHeaderText("kimi"));
        Assert.Contains("Cookie", UiStrings.ConnTokenHeaderText("mimo"));
        Assert.Contains("herald:feed", UiStrings.ConnHeraldFeedTokenHint);
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void FeedbackTemplates_KeepSlotsPerLanguage()
    {
        Assert.Equal("✗ Connection ci-e2e already exists.", UiStrings.ConnErrExists("ci-e2e"));
        Assert.Equal("✓ Connection ci-e2e saved.", UiStrings.ConnSaved("ci-e2e"));
        Assert.Equal("✗ Test failed: boom", UiStrings.ConnTestFailed("boom"));
        Assert.Equal("✗ Test failed: boom", UiStrings.ConnStateFailed(": boom"));
        Assert.Equal("✗ No provider for connection type nope.", UiStrings.ConnTestNoProvider("nope"));
        Assert.Equal("Saved · Unverified", UiStrings.ConnStateSaved);
        Assert.Equal(": ", UiStrings.ConnDetailSep);
        Assert.Equal("✗ ci unreachable: boom.", UiStrings.ConnTestOffline("ci", ": boom"));
        UiStrings.SetLanguage("zh");
        Assert.Equal("✗ 连接 ci-e2e 已存在。", UiStrings.ConnErrExists("ci-e2e"));
        Assert.Equal("✓ 连接 ci-e2e 已保存。", UiStrings.ConnSaved("ci-e2e"));
        Assert.Equal("✗ 测试失败：boom", UiStrings.ConnTestFailed("boom"));
        Assert.Equal("✗ 测试失败：boom", UiStrings.ConnStateFailed("：boom"));
        Assert.Equal("：", UiStrings.ConnDetailSep);
        Assert.Equal("✗ ci 不可达：boom。", UiStrings.ConnTestOffline("ci", "：boom"));
        Assert.Equal("已保存 · 待验证", UiStrings.ConnStateSaved);
        UiStrings.SetLanguage("en"); // 收尾复位
    }
}
