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

    /// <summary>语义四态（v2 设计稿色板）：success/warning/error/offline 与 prototype-v2.html
    /// :root / data-theme="light" 同源。可配置覆盖仍走 UiPalette.SeverityColor（实时读 config）——
    /// 凡窗口持有 UiPalette 实例处一律用实例口径，本组仅供无实例的静态构造面回退。</summary>
    public static global::Windows.UI.Color StatusOk() => FromHex(IsDark ? PaletteResolver.V2SuccessDark : PaletteResolver.V2SuccessLight);
    public static global::Windows.UI.Color StatusWarn() => FromHex(IsDark ? PaletteResolver.V2WarningDark : PaletteResolver.V2WarningLight);
    public static global::Windows.UI.Color StatusCrit() => FromHex(IsDark ? PaletteResolver.V2ErrorDark : PaletteResolver.V2ErrorLight);
    public static global::Windows.UI.Color StatusOff() => FromHex(PaletteResolver.V2Offline);

    /// <summary>v2 语义色单入口：UI 级别色按深浅主题取 v2 色板，配置覆盖仍由 UiPalette 优先。</summary>
    public static global::Windows.UI.Color Severity(global::Beacon.Core.Models.Severity severity, bool offline = false) => offline
        ? StatusOff()
        : severity switch
        {
            global::Beacon.Core.Models.Severity.Success => StatusOk(),
            global::Beacon.Core.Models.Severity.Warning => StatusWarn(),
            global::Beacon.Core.Models.Severity.Error or global::Beacon.Core.Models.Severity.Critical => StatusCrit(),
            global::Beacon.Core.Models.Severity.Info => AccentFill(),
            _ => StatusOff(),
        };

    /// <summary>强调色（v2 --blue）：深色主题 #7ea9e8、浅色主题 #435bae。</summary>
    public static global::Windows.UI.Color AccentFill() => FromHex(IsDark ? PaletteResolver.V2InfoDark : PaletteResolver.V2InfoLight);
    public static global::Windows.UI.Color AccentText() => AccentFill();

    /// <summary>品牌色（v2 --accent）：深色 #e0607f、浅色 #af234a。</summary>
    public static global::Windows.UI.Color Brand() => FromHex(IsDark ? PaletteResolver.V2BrandDark : PaletteResolver.V2BrandLight);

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
