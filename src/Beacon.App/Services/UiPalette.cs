using Beacon.App.Windows;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Beacon.Storage;

namespace Beacon.App.Services;

/// <summary>
/// UI 级别色解析（B-706，RFC §4.1/§6.2.8）：每次渲染实时读 config.json 的 appearance.SeverityColors，
/// 设置改色即刻生效、无需重启；优先级 Widget &gt; 级别 &gt; 默认，非法值回退默认（PaletteResolver 纯函数，Core.Tests 覆盖）。
/// </summary>
internal sealed class UiPalette
{
    private readonly JsonConfigurationStore _config;

    public UiPalette(JsonConfigurationStore config) => _config = config;

    /// <summary>密度档（Phase 5 行 5）：每次渲染实时读 config——与 SeverityColor 同「设置改档即刻生效、无需重启」口径。
    /// PinTile 等拿不到 runtime 的构造面经 palette 读档（Core UiDensity fail-open 解析在上游）。</summary>
    public string Density => _config.App.Appearance.Density;

    /// <summary>解析状态灯最终色；widgetOverride 为该 Widget 的 colorOverride（可空）。</summary>
    public global::Windows.UI.Color SeverityColor(Severity severity, bool offline = false, string? widgetOverride = null)
    {
        // 显式覆盖（组件级 > 级别配置）优先；未覆盖时统一走 v2 设计稿的深浅主题色板。
        if (PaletteResolver.TryParseHex(widgetOverride, out var widgetArgb))
        {
            return FromArgb(widgetArgb);
        }
        var key = offline ? PaletteResolver.OfflineKey : PaletteResolver.KeyOf(severity);
        if (_config.App.Appearance.SeverityColors.TryGetValue(key, out var hex)
            && PaletteResolver.TryParseHex(hex, out var configured))
        {
            return FromArgb(configured);
        }
        return ThemeColors.Severity(severity, offline);
    }

    private static global::Windows.UI.Color FromArgb(uint argb) => new()
    {
        A = (byte)(argb >> 24),
        R = (byte)(argb >> 16),
        G = (byte)(argb >> 8),
        B = (byte)argb,
    };
}
