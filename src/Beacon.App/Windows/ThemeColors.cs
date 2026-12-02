using Beacon.Core.Models;
using Beacon.Core.Services;
using Microsoft.UI.Xaml;

namespace Beacon.App.Windows;

/// <summary>主题色桥：Core 高对比调色板（可测元组）→ WinUI 画刷。
/// 悬浮 tile 实色底 + 主题感知前景（浅底深字/深底亮字，WCAG AA 4.5:1，
/// 配对断言见 Core.Tests/ContrastMathTests）。IsDark 读 ThemeRuntime 实时单源
/// （BEACON-THEME-001：设置切主题即时生效，不再锁启动口径）。</summary>
internal static class ThemeColors
{
    private static bool IsDark => ThemeRuntime.IsDark;

    /// <summary>config theme 三态 → 根元素覆盖值：light/dark 绝对、system 回 Default
    /// （Default = 跟随 Application.RequestedTheme，构造器已按同一 config 设好，两口径一致）。</summary>
    public static ElementTheme RootTheme(string? theme) => theme?.Trim().ToLowerInvariant() switch
    {
        "light" => ElementTheme.Light,
        "dark" => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    /// <summary>把 config 三态刷到窗口根元素（BEACON-THEME-001：WinUI3 Application.RequestedTheme
    /// 构造期锁死，活窗即时切换只能走 FrameworkElement.RequestedTheme；ThemeResource 消费面随根元素
    /// 一次性重绘，同值重设无副作用——ApplySettingsEffects 每次设置应用都重放三窗）。</summary>
    public static void ApplyRootTheme(FrameworkElement? root, string? theme)
    {
        if (root is not null)
        {
            root.RequestedTheme = RootTheme(theme);
        }
    }

    public static global::Windows.UI.Color Surface() => Solid(HighContrastPalette.Surface(IsDark));
    public static global::Windows.UI.Color Label() => Solid(HighContrastPalette.Label(IsDark));
    public static global::Windows.UI.Color Value() => Solid(HighContrastPalette.Value(IsDark));

    /// <summary>语义四态（2026-10-29 UI 升级）：默认色板的静态镜像，取自 PaletteResolver.Defaults 同一真源
    /// （success/warning=warn/error+critical=crit/offline=off）。可配置覆盖仍走 UiPalette.SeverityColor
    /// （实时读 config）——凡窗口持有 UiPalette 实例处一律用实例口径，本组仅供无实例的静态构造面回退。</summary>
    public static global::Windows.UI.Color StatusOk() => FromHex(PaletteResolver.Defaults[Severity.Success]);
    public static global::Windows.UI.Color StatusWarn() => FromHex(PaletteResolver.Defaults[Severity.Warning]);
    public static global::Windows.UI.Color StatusCrit() => FromHex(PaletteResolver.Defaults[Severity.Error]);
    public static global::Windows.UI.Color StatusOff() => FromHex(PaletteResolver.DefaultOfflineHex);

    /// <summary>强调色：填充面恒 #2563EB（白字 4.5:1，chip 激活态沿用值）；文本面深色主题提亮一档。</summary>
    public static global::Windows.UI.Color AccentFill() => SeverityPalette.Rgb(255, 37, 99, 235);
    public static global::Windows.UI.Color AccentText() => IsDark ? SeverityPalette.Rgb(255, 147, 197, 253) : SeverityPalette.Rgb(255, 37, 99, 235);

    /// <summary>品牌色 #e0607f（docs/public/img/logo.svg 与 logo-v2.svg 同值；看板品牌标沿用——
    /// 仅用于品牌标识别位，级别语义色仍以 PaletteResolver 为准，两系不混用）。</summary>
    public static global::Windows.UI.Color Brand() => SeverityPalette.Rgb(255, 224, 96, 127);

    /// <summary>品牌色低透明填充：选中卡片底（SOURCES-UX 统一选中态），深浅主题同色相、不脏灰。</summary>
    public static global::Windows.UI.Color BrandHalo() => Halo(Brand(), IsDark ? (byte)52 : (byte)34);

    /// <summary>文本角色三档（收编散落灰值：胶囊/面板/行内 241,245,249 与 30,41,59 等 hex 字面量统一于此）。</summary>
    public static global::Windows.UI.Color TextPrimary() => IsDark ? SeverityPalette.Rgb(255, 241, 245, 249) : SeverityPalette.Rgb(255, 15, 23, 42);
    public static global::Windows.UI.Color TextSecondary() => IsDark ? SeverityPalette.Rgb(255, 148, 163, 184) : SeverityPalette.Rgb(255, 100, 116, 139);
    public static global::Windows.UI.Color TextTertiary() => IsDark ? SeverityPalette.Rgb(255, 100, 116, 139) : SeverityPalette.Rgb(255, 148, 163, 184);

    /// <summary>卡片面：深色=6% 白叠层（A=16），浅色=6% 黑叠层（A=16）——比主题 CardBackground 更轻的内层底。</summary>
    public static global::Windows.UI.Color SurfaceCard() => IsDark ? SeverityPalette.Rgb(16, 255, 255, 255) : SeverityPalette.Rgb(16, 15, 23, 42);

    /// <summary>光晕色：状态色降透明度（微光晕层与核心灯同色异alpha，色相同源不漂移）。</summary>
    public static global::Windows.UI.Color Halo(global::Windows.UI.Color color, byte alpha) => new() { A = alpha, R = color.R, G = color.G, B = color.B };

    /// <summary>悬浮岛收起态曲面底（观感技法学自 BrimDeck 结构：分层窗口上的曲面恒为不透明纯黑——
    /// 半透明底在合成时与壁纸半混合，边缘像素发灰；实底则轮廓像素级干净，白字对比恒定）。</summary>
    public static global::Windows.UI.Color IslandPill() => SeverityPalette.Rgb(255, 0, 0, 0);

    /// <summary>悬浮岛发丝内缘（BrimDeck 技法：α≈7% 白、2×宽度描边裁掉外侧一半 → 恒为 1px 的内侧细缘，
    /// 在同色壁纸上仍读得出轮廓，又不抢内容）。</summary>
    public static global::Windows.UI.Color IslandHairline() => SeverityPalette.Rgb(18, 255, 255, 255);

    /// <summary>悬浮岛药丸上的文字色：恒近白（岛底恒黑，与主题无关）。</summary>
    public static global::Windows.UI.Color IslandText() => SeverityPalette.Rgb(255, 241, 245, 249);

    /// <summary>设置页模块图标前景：按 tint 亮度选白/黑（亮底必须用黑，白字在橙/绿/青底不足 4.5:1）。</summary>
    public static global::Windows.UI.Color IconOnTint(global::Windows.UI.Color tint)
    {
        var foreground = HighContrastPalette.IconOnTint(tint.R, tint.G, tint.B);
        return Solid(foreground);
    }

    private static global::Windows.UI.Color Solid((byte R, byte G, byte B) rgb) => SeverityPalette.Rgb(255, rgb.R, rgb.G, rgb.B);

    private static global::Windows.UI.Color FromHex(string hex)
    {
        PaletteResolver.TryParseHex(hex, out var argb);
        return new global::Windows.UI.Color
        {
            A = (byte)(argb >> 24),
            R = (byte)(argb >> 16),
            G = (byte)(argb >> 8),
            B = (byte)argb,
        };
    }
}
