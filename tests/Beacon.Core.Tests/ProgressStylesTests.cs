using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>
/// 额度显示方式三值解析（AQUA-001，2026-11-15 用户令「整行水族箱」）：bar 默认 / pool 显式 /
/// aquarium 显式；缺省/非法一律落 bar（pool 绝不做默认路径的 2026-10-11 纪律延伸到第三值）。
/// 波纹 off 档静止门：motion 显式 off = 静止（B-707 纪律），reduced/full/缺省放行。
/// </summary>
public sealed class ProgressStylesTests
{
    [Theory]
    [InlineData(null, "bar")]
    [InlineData("", "bar")]
    [InlineData("   ", "bar")]
    [InlineData("bar", "bar")]
    [InlineData("BAR", "bar")]
    [InlineData("pool", "pool")]
    [InlineData("POOL", "pool")]
    [InlineData("aquarium", "aquarium")]
    [InlineData("AQUARIUM", "aquarium")]
    [InlineData("ring", "ring")]
    [InlineData("RING", "ring")]
    [InlineData("number", "number")]
    [InlineData(" NUMBER ", "number")]
    [InlineData(" aquarium ", "aquarium")]
    [InlineData("circle", "bar")] // 非法值落 bar（fail-open）
    [InlineData("tank", "bar")]
    public void Resolve_ThreeValues_UnknownFallsBackToBar(string? raw, string expected)
        => Assert.Equal(expected, ProgressStyles.Resolve(raw));

    [Fact]
    public void Resolve_Constants_MatchCanonicalValues()
    {
        Assert.Equal("bar", ProgressStyles.Bar);
        Assert.Equal("pool", ProgressStyles.Pool);
        Assert.Equal("aquarium", ProgressStyles.Aquarium);
        Assert.Equal("ring", ProgressStyles.Ring);
        Assert.Equal("number", ProgressStyles.Number);
    }

    [Theory]
    [InlineData("off", false)]
    [InlineData("OFF", false)]
    [InlineData(" off ", false)]
    [InlineData("reduced", true)]
    [InlineData("full", true)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("unknown", true)] // 非法动效档不在 off 门上（Mode 解析侧已落 reduced）
    public void WavesAnimate_OffGate_MatchesB707Discipline(string? motionMode, bool expected)
        => Assert.Equal(expected, ProgressStyles.WavesAnimate(motionMode));

    // —— V2-STYLE-3：按位置独立样式（per-widget per-surface）——

    [Fact]
    public void ResolveFor_NoConfig_FallsBackToGlobal()
        => Assert.Equal(ProgressStyles.Aquarium, ProgressStyles.ResolveFor(null, ProgressStyles.SurfaceDesktop, "aquarium"));

    [Fact]
    public void ResolveFor_NoSurfaceOverride_UsesLegacyWidgetOverride()
    {
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["progressStyle"] = "pool" };
        Assert.Equal(ProgressStyles.Pool, ProgressStyles.ResolveFor(config, ProgressStyles.SurfaceIsland, "bar"));
    }

    [Fact]
    public void ResolveFor_SurfaceOverride_WinsOverLegacyAndGlobal()
    {
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["progressStyle"] = "pool",
            ["progressStyle.board"] = "aquarium",
        };
        Assert.Equal(ProgressStyles.Aquarium, ProgressStyles.ResolveFor(config, ProgressStyles.SurfaceBoard, "bar"));
        Assert.Equal(ProgressStyles.Pool, ProgressStyles.ResolveFor(config, ProgressStyles.SurfaceDetail, "bar"));
    }

    [Theory]
    [InlineData("desktop")]
    [InlineData("island")]
    [InlineData("board")]
    [InlineData("detail")]
    public void ResolveFor_EachSurface_IsIndependent(string surface)
    {
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["progressStyle.desktop"] = "bar",
            ["progressStyle.island"] = "pool",
            ["progressStyle.board"] = "aquarium",
            // detail 未设 → 继承全局
        };
        var expected = surface switch
        {
            "desktop" => ProgressStyles.Bar,
            "island" => ProgressStyles.Pool,
            "board" => ProgressStyles.Aquarium,
            _ => ProgressStyles.Pool, // 全局
        };
        Assert.Equal(expected, ProgressStyles.ResolveFor(config, surface, "pool"));
    }

    [Theory]
    [InlineData("circle")]
    [InlineData("tank")]
    public void ResolveFor_InvalidSurfaceOverride_FallsBackToBar(string invalid)
    {
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["progressStyle.desktop"] = invalid,
        };
        // 位置键有值但非法 → Resolve fail-open 回 bar（与 ProgressStyles.Resolve 同纪律）
        Assert.Equal(ProgressStyles.Bar, ProgressStyles.ResolveFor(config, ProgressStyles.SurfaceDesktop, "pool"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolveFor_BlankSurfaceOverride_FallsBackToGlobal(string blank)
    {
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["progressStyle.desktop"] = blank,
        };
        Assert.Equal(ProgressStyles.Pool, ProgressStyles.ResolveFor(config, ProgressStyles.SurfaceDesktop, "pool"));
    }

    [Fact]
    public void ResolveFor_UnknownSurface_FallsBackToLegacyOrGlobal()
    {
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["progressStyle.desktop"] = "aquarium",
        };
        Assert.Equal(ProgressStyles.Bar, ProgressStyles.ResolveFor(config, "unexpected", "bar"));
    }

    [Fact]
    public void SurfaceOverride_ReturnsNullForUnset()
    {
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["progressStyle"] = "pool" };
        Assert.Null(ProgressStyles.SurfaceOverride(config, ProgressStyles.SurfaceIsland));
        Assert.Equal("aquarium", ProgressStyles.SurfaceOverride(
            new Dictionary<string, string> { ["progressStyle.island"] = "aquarium" }, ProgressStyles.SurfaceIsland));
    }

    [Fact]
    public void Surfaces_ContainsAllFourLocations()
        => Assert.Equal(["desktop", "island", "board", "detail"], ProgressStyles.Surfaces);
}
