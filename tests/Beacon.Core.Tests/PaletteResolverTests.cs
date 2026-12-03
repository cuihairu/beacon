using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>B-706 验收：Widget &gt; 级别 &gt; 默认优先级、非法值回退、offline 键、六级默认色。</summary>
public sealed class PaletteResolverTests
{
    /// <summary>v2 设计稿色板（prototype-v2.html :root / data-theme="light"）单源锁定，
    /// UI 级语义色统一走这组常量，改动即视为设计稿漂移。</summary>
    [Fact]
    public void V2Palette_MatchesPrototypeDesignTokens()
    {
        Assert.Equal("#e0607f", PaletteResolver.V2BrandDark);
        Assert.Equal("#af234a", PaletteResolver.V2BrandLight);
        Assert.Equal("#57c99b", PaletteResolver.V2SuccessDark);
        Assert.Equal("#227251", PaletteResolver.V2SuccessLight);
        Assert.Equal("#e3a94d", PaletteResolver.V2WarningDark);
        Assert.Equal("#8b591b", PaletteResolver.V2WarningLight);
        Assert.Equal("#e46a72", PaletteResolver.V2ErrorDark);
        Assert.Equal("#a8304b", PaletteResolver.V2ErrorLight);
        Assert.Equal("#7ea9e8", PaletteResolver.V2InfoDark);
        Assert.Equal("#435bae", PaletteResolver.V2InfoLight);
        Assert.Equal("#8d92a1", PaletteResolver.V2Offline);
    }

    [Fact]
    public void Resolve_NoOverrides_ReturnsDefaultForEverySeverity()
    {
        foreach (var (severity, hex) in PaletteResolver.Defaults)
        {
            Assert.Equal(Parse(hex), PaletteResolver.Resolve(null, null, severity, offline: false));
        }
        Assert.Equal(Parse(PaletteResolver.DefaultOfflineHex), PaletteResolver.Resolve(null, null, Severity.Warning, offline: true));
    }

    [Fact]
    public void Resolve_LevelOverride_BeatsDefault()
    {
        var levels = new Dictionary<string, string> { ["warning"] = "#112233" };
        Assert.Equal(0xff112233u, PaletteResolver.Resolve(levels, null, Severity.Warning, offline: false));
    }

    [Fact]
    public void Resolve_WidgetOverride_BeatsLevelOverride()
    {
        var levels = new Dictionary<string, string> { ["error"] = "#112233" };
        Assert.Equal(0xff445566u, PaletteResolver.Resolve(levels, "#445566", Severity.Error, offline: false));
    }

    [Theory]
    [InlineData("not-a-color", "#112233")] // Widget 坏值 → 级别覆盖
    [InlineData("", "#112233")]
    [InlineData("#12345", "#112233")]      // 长度不对
    public void Resolve_InvalidWidgetOverride_FallsBackToLevel(string bad, string expect)
    {
        var levels = new Dictionary<string, string> { ["error"] = expect };
        Assert.Equal(Parse(expect), PaletteResolver.Resolve(levels, bad, Severity.Error, offline: false));
    }

    [Fact]
    public void Resolve_InvalidLevelOverride_FallsBackToDefault()
    {
        var levels = new Dictionary<string, string> { ["critical"] = "zzz" };
        Assert.Equal(Parse(PaletteResolver.Defaults[Severity.Critical]),
            PaletteResolver.Resolve(levels, null, Severity.Critical, offline: false));
    }

    [Fact]
    public void Resolve_OfflineKey_IndependentOfSeverity()
    {
        var levels = new Dictionary<string, string> { ["offline"] = "#010203" };
        Assert.Equal(0xff010203u, PaletteResolver.Resolve(levels, null, Severity.Success, offline: true));
    }

    [Fact]
    public void Keys_AreCaseInsensitive_WhenDictionaryIsConfigShaped()
    {
        // config.json 反序列化为 OrdinalIgnoreCase 字典（AppearanceConfig.SeverityColors）
        var levels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["WARNING"] = "#abcdef" };
        Assert.Equal(0xffabcdefu, PaletteResolver.Resolve(levels, null, Severity.Warning, offline: false));
    }

    [Theory]
    [InlineData("#3fb950", true)]
    [InlineData("3fb950", true)]           // 无 # 也接受
    [InlineData("#80ff3fb950", false)]     // 10 位不存在
    [InlineData("#80ff3fb9", true)]        // AARRGGBB 8 位
    [InlineData("#fff", false)]            // 3 位简写不接受（配置只走 6/8）
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TryParseHex_AcceptsConfigFormatsOnly(string? hex, bool ok)
    {
        Assert.Equal(ok, PaletteResolver.TryParseHex(hex, out _));
    }

    private static uint Parse(string hex)
    {
        Assert.True(PaletteResolver.TryParseHex(hex, out var argb));
        return argb;
    }
}
