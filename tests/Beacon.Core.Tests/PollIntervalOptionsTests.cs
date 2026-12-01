using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>
/// 全局检查频率档（SET-UX-01，2026-11-23 用户令原型落地批1）：预设五档 + 预设外合法旧值
/// 「自定义」回显。行为锁：
/// ① 预设档固定五档（0=按组件档位 / 15 / 30 / 60 / 300）——下拉标签按语言取词（I18N-SETTINGS-1 批 4）；
/// ② 非预设正整数判自定义（120=旧配置真实卡过用户的值）；
/// ③ 自定义标签 60 进位分秒（120→「2 分钟」、90→「1 分 30 秒」、45→「45 秒」）；
/// ④ 非正值炸响（0 由预设承载，不走自定义路径）。
/// 与 UiStringsTests 同集合串行（语言是静态全局量）。
/// </summary>
[Collection("UiStrings")]
public sealed class PollIntervalOptionsTests
{
    public PollIntervalOptionsTests()
    {
        UiStrings.SetLanguage("en"); // 每例归位：静态状态不跨例漂移
    }

    // —— 预设档：五档固定（0=按组件档位在册，既有下拉口径不变） ——

    [Fact]
    public void Presets_ContainsFiveTiers_WithZeroDefault()
    {
        Assert.Equal(
            [(0, "Per component tier (default)"), (15, "15 s"), (30, "30 s"), (60, "1 min"), (300, "5 min")],
            PollIntervalOptions.Presets.ToArray());
        Assert.Equal([0, 15, 30, 60, 300], PollIntervalOptions.PresetSeconds);
    }

    [Fact]
    public void Presets_FollowLanguage_OnEveryAccess()
    {
        // 标签按访问计算：切语言后不重建对象即得新词（设置页重建下拉直接受益）
        UiStrings.SetLanguage("zh");
        Assert.Equal(
            [(0, "按组件档位（默认）"), (15, "15 秒"), (30, "30 秒"), (60, "1 分钟"), (300, "5 分钟")],
            PollIntervalOptions.Presets.ToArray());
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(300)]
    public void IsPreset_KnownTiers_True(int seconds)
        => Assert.True(PollIntervalOptions.IsPreset(seconds));

    [Theory]
    [InlineData(120)]
    [InlineData(45)]
    [InlineData(90)]
    [InlineData(3600)]
    public void IsPreset_LegalNonPreset_False(int seconds)
        => Assert.False(PollIntervalOptions.IsPreset(seconds));

    // —— 自定义标签：分秒 60 进位 ——

    [Theory]
    [InlineData(120, "Custom · 2 min")]
    [InlineData(3600, "Custom · 60 min")]
    [InlineData(45, "Custom · 45 s")]
    [InlineData(90, "Custom · 1 min 30 s")]
    [InlineData(75, "Custom · 1 min 15 s")]
    public void CustomLabel_FormatsMinutesAndSeconds(int seconds, string expected)
        => Assert.Equal(expected, PollIntervalOptions.CustomLabel(seconds));

    [Theory]
    [InlineData(120, "自定义 · 2 分钟")]
    [InlineData(45, "自定义 · 45 秒")]
    [InlineData(90, "自定义 · 1 分 30 秒")]
    public void CustomLabel_Chinese(int seconds, string expected)
    {
        UiStrings.SetLanguage("zh");
        Assert.Equal(expected, PollIntervalOptions.CustomLabel(seconds));
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void CustomLabel_NonPositive_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PollIntervalOptions.CustomLabel(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PollIntervalOptions.CustomLabel(-30));
    }
}
