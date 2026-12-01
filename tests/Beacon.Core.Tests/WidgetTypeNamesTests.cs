using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>
/// 组件类型短名表（tile 标签/看板来源 chip 共用）：全前缀映射 + 未知前缀退类型尾段。
/// 背景：PinTile 标签旧兜底取类型尾段，ark.usage tile 显示成「usage」——字段名冒充显示名。
/// I18N-SETTINGS-1 批 5a：含中文的六前缀经 UiStrings type.short.* 取词随语言（与 UiStrings 同集合串行）。
/// </summary>
[Collection("UiStrings")]
public sealed class WidgetTypeNamesTests : IDisposable
{
    public WidgetTypeNamesTests() => UiStrings.SetLanguage("zh"); // 每例归位：静态状态不跨例漂移

    public void Dispose() => UiStrings.SetLanguage("en");

    [Theory]
    [InlineData("ark.usage", "火山方舟")]
    [InlineData("bigmodel.usage", "智谱")]
    [InlineData("mimo.usage", "小米 MiMo")]
    [InlineData("qwen.usage", "阿里千问")]
    [InlineData("sensenova.usage", "商汤")]
    [InlineData("machine.cpu", "本机")]
    [InlineData("deepseek.balance", "DeepSeek")]
    [InlineData("kimi.coding", "Kimi")]
    [InlineData("github.pull_requests", "GitHub")]
    [InlineData("github.actions.runs", "GitHub")]
    [InlineData("http.quota", "HTTP")]
    [InlineData("claude.usage", "Claude")]
    [InlineData("codex.usage", "Codex")]
    [InlineData("copilot.usage", "Copilot")]
    [InlineData("opencode.usage", "OpenCode")]
    public void Of_KnownPrefixes_MapToConnectionTypeShortName(string widgetType, string expected)
        => Assert.Equal(expected, WidgetTypeNames.Of(widgetType));

    [Theory]
    [InlineData("unknown.type", "type")] // 未知前缀退尾段（命名缺失不阻断渲染）
    [InlineData("unknown", "unknown")]
    [InlineData("ARK.USAGE", "火山方舟")] // 前缀大小写不敏感
    public void Of_UnknownOrCased_FallsBackSafely(string widgetType, string expected)
        => Assert.Equal(expected, WidgetTypeNames.Of(widgetType));

    [Fact]
    public void Of_LocalizedPrefixes_FollowLanguage_BrandNamesStayNeutral()
    {
        // 切英文：六个本地化前缀换词，品牌名不动，未知前缀仍退尾段
        UiStrings.SetLanguage("en");
        Assert.Equal("Volcano Ark", WidgetTypeNames.Of("ark.usage"));
        Assert.Equal("Zhipu", WidgetTypeNames.Of("bigmodel.usage"));
        Assert.Equal("Xiaomi MiMo", WidgetTypeNames.Of("mimo.usage"));
        Assert.Equal("Qwen", WidgetTypeNames.Of("qwen.usage"));
        Assert.Equal("SenseTime", WidgetTypeNames.Of("sensenova.usage"));
        Assert.Equal("This PC", WidgetTypeNames.Of("machine.cpu"));
        Assert.Equal("DeepSeek", WidgetTypeNames.Of("deepseek.balance"));
        Assert.Equal("type", WidgetTypeNames.Of("unknown.type"));
    }
}
