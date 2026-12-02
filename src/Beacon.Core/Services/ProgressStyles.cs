namespace Beacon.Core.Services;

/// <summary>
/// 额度显示方式三值单源（AQUA-001，2026-11-15 用户令「整行水族箱」）：bar（默认，底部线性条）/
/// pool（圆池注水，旧特效仅显式选择）/ aquarium（整行水族箱：文字行下方通栏活水，水位=进度）。
/// 缺省/非法值一律落 bar（与 AppConfig.ProgressStyle 默认同口径——pool 绝不做默认路径的纪律不变，
/// aquarium 同样仅显式选择）。组件级 widgets.json config.progressStyle 覆盖外观设置时同走本解析。
/// </summary>
public static class ProgressStyles
{
    public const string Bar = "bar";

    public const string Pool = "pool";

    public const string Aquarium = "aquarium";

    /// <summary>圆环：突出已用比例，桌面/详情等位置的紧凑读数档（v2 设计稿样式库）。</summary>
    public const string Ring = "ring";

    /// <summary>数字卡：优先读精确值（v2 设计稿样式库）。</summary>
    public const string Number = "number";

    // —— V2-STYLE-3 按位置独立样式的位置键（四位置封闭词表，UI page.style.surface.* 同序）——
    public const string SurfaceDesktop = "desktop";
    public const string SurfaceIsland = "island";
    public const string SurfaceBoard = "board";
    public const string SurfaceDetail = "detail";

    /// <summary>全部位置键（样式页 tabs / 批量读写 / 测试共用单源）。</summary>
    public static readonly string[] Surfaces = [SurfaceDesktop, SurfaceIsland, SurfaceBoard, SurfaceDetail];

    /// <summary>位置样式配置键前缀：widgets.json config 里按 "progressStyle.{surface}" 存各位置档
    /// （与既有 "progressStyle" 全局组件覆盖同族；大小写不敏感字典、值仍走 Resolve fail-open）。</summary>
    public const string SurfaceKeyPrefix = "progressStyle.";

    /// <summary>解析显示方式：缺省/空白/非法一律回 bar（fail-open 同 UiDensity 口径——
    /// 配置打错不构成换默认渲染路径的理由）。</summary>
    public static string Resolve(string? raw)
        => (raw?.Trim().ToLowerInvariant()) switch
        {
            "pool" => Pool,
            "aquarium" => Aquarium,
            "ring" => Ring,
            "number" => Number,
            _ => Bar,
        };

    /// <summary>V2-STYLE-3 按位置解析显示方式（同一组件在各位置不同呈现的 Core 单源）：
    /// ① 位置覆盖 config["progressStyle.{surface}"] 有值 → Resolve（非法回 bar）；
    /// ② 旧组件级 config["progressStyle"] 有值 → Resolve（存量兼容，原 PinTile 行为）；
    /// ③ 都没有 → Resolve(global)（外观/全局档）。未知 surface 直接走 ②③（fail-open，不炸）。
    /// </summary>
    public static string ResolveFor(
        IReadOnlyDictionary<string, string>? config,
        string? surface,
        string? globalStyle)
    {
        if (config is not null && !string.IsNullOrWhiteSpace(surface)
            && config.TryGetValue(SurfaceKeyPrefix + surface, out var perSurface)
            && !string.IsNullOrWhiteSpace(perSurface))
        {
            return Resolve(perSurface);
        }
        if (config is not null && config.TryGetValue("progressStyle", out var legacy) && !string.IsNullOrWhiteSpace(legacy))
        {
            return Resolve(legacy);
        }
        return Resolve(globalStyle);
    }

    /// <summary>位置样式原始值（null=未设，继承全局/组件档）——设置页显示「跟随默认」用。</summary>
    public static string? SurfaceOverride(IReadOnlyDictionary<string, string>? config, string? surface)
        => config is not null && !string.IsNullOrWhiteSpace(surface)
            && config.TryGetValue(SurfaceKeyPrefix + surface, out var value)
            && !string.IsNullOrWhiteSpace(value)
                ? value
                : null;

    /// <summary>装饰性循环动画是否放行（水族箱波纹的 off 档静止门，B-707 同一纪律）：
    /// motion mode 显式 "off" = 静止；reduced/full/缺省 = 放行（波纹是常驻装饰，不是 full 档专属）。</summary>
    public static bool WavesAnimate(string? motionMode)
        => !string.Equals(motionMode?.Trim().ToLowerInvariant(), "off", StringComparison.Ordinal);
}
