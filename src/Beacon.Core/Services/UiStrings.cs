using System.Globalization;

namespace Beacon.Core.Services;

/// <summary>
/// 界面文案目录（2026-10-14 用户单②：看板缺中文 + 托盘菜单随语言切换）。
/// 本仓此前无 i18n 机制（src/ 与 docs/ 全量 grep Localization/LocalizedString/I18n 零命中）——
/// 这就是唯一一套：看板（QuickPanelWindow）、托盘菜单（TrayIconService）、设置页新增控件
/// 全部经此取词，不另起第二套。语言切换经 <see cref="LanguageChanged"/> 广播，订阅方重画文案。
/// 覆盖面 = 看板 + 托盘菜单 + 设置新增项；设置页存量中文文案未整体迁移（记录在案，后续单）。
/// </summary>
public static partial class UiStrings
{
    private const string En = "en";
    private const string Zh = "zh";

    private static IReadOnlyDictionary<string, string> _current;

    // 两字典在生成 partial 中；静态构造在全部字段初始化之后运行，避免跨 partial 的初始化顺序依赖。
    static UiStrings()
    {
        _current = English;
    }

    /// <summary>当前语言（"en"/"zh"；空串入参解析后落其一）。</summary>
    public static string Language { get; private set; } = En;

    /// <summary>语言切换广播（设置页 UI 线程触发；订阅方按自身线程口径重画）。</summary>
    public static event Action? LanguageChanged;

    /// <summary>
    /// 显式 "en"/"zh"；空串/其他 = 跟随系统 UI 文化（zh 族 → zh，其余 en；CI 无 ICU 的 invariant
    /// 环境同样落 en）。同值幂等不广播。
    /// </summary>
    public static void SetLanguage(string language)
    {
        var resolved = Resolve(language);
        if (resolved == Language)
        {
            return;
        }
        _current = resolved == Zh ? Chinese : English;
        Language = resolved;
        LanguageChanged?.Invoke();
    }

    /// <summary>取词：当前语言缺键退英语，再缺退键名（不抛——文案缺失不阻断渲染）。</summary>
    public static string Get(string key)
        => _current.TryGetValue(key, out var value) ? value : English.GetValueOrDefault(key, key);

    /// <summary>某语言的全部键（双语键集一致性单测用）。</summary>
    public static IReadOnlyCollection<string> Keys(string language)
        => language == Zh ? Chinese.Keys : English.Keys;

    private static string Resolve(string language)
    {
        var normalized = (language ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized is En or Zh)
        {
            return normalized;
        }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Zh ? Zh : En;
    }

    // —— 具名入口（调用点不散字符串键）——


    // —— 连接编辑器 / 连接行 / 状态 chip / 测试反馈（设置页存量硬编码迁移批 2）——
    /// <summary>连接类型的人话标签；未登记的类型原样返回，不把 raw key 泄露给用户。</summary>
    public static string ConnTypeLabel(string type)
        => Get($"conn.type.{type}") is { } label && label != $"conn.type.{type}" ? label : type;
    /// <summary>Endpoint 框头（conn.endpoint.{type}）；未登记类型退 default（不露键名）。</summary>
    public static string ConnEndpointHeaderText(string? type)
        => Get($"conn.endpoint.{type}") is { } text && !text.StartsWith("conn.endpoint.", StringComparison.Ordinal) ? text : Get("conn.endpoint.default");
    /// <summary>Token 框头（conn.token.{type}）；未登记类型退 default（不露键名）。</summary>
    public static string ConnTokenHeaderText(string? type)
        => Get($"conn.token.{type}") is { } text && !text.StartsWith("conn.token.", StringComparison.Ordinal) ? text : Get("conn.token.default");

    // —— Provider 三步向导（WIZARD-3STEP-1：数据源 → 展示 → 动作）——
    /// <summary>步骤状态词（done/active/pending/skipped，也作 UIA ItemStatus 供 CI 断言）。</summary>
    public static string ProviderStepStateText(string stateKey) => Get($"provider.step.state.{stateKey}");
    /// <summary>内置动作名：键为 WidgetActionCatalog 的 builtin.* 常量（provider.step.{key}）。</summary>
    public static string ProviderStepBuiltIn(string key) => Get($"provider.step.{key}");

    // —— 动作编辑器（自定义动作页与向导步骤③共用）——
    /// <summary>动作类型标签；未登记的类型原样返回（不露键名）。</summary>
    public static string ActionTypeLabel(string type)
        => Get($"actions.type.{type}") is { } label && !label.StartsWith("actions.type.", StringComparison.Ordinal) ? label : type;

    // —— 组件向导（步骤②）/ 组件行 / 通知规则 / Provider 页（设置页存量硬编码迁移批 1）——
    public static string WidgetTierLabel(string tier) => Get($"widget.tier.{tier}");
    public static string WidgetIntervalLabel(string seconds) => Get($"widget.interval.{seconds}");
    /// <summary>页头能力句：已登记 provider 走能力 token 派生，未登记类型退原句（不露键名）。</summary>
    public static string ProviderReadsText(string type)
        => ProviderCapabilities.Find(type) is { } capability
            ? capability.Describe()
            : Get($"provider.reads.{type}") is { } text && !text.StartsWith("provider.reads.", StringComparison.Ordinal)
                ? text
                : Get("provider.reads.default");
    /// <summary>空态句：已登记 provider 走凭据/连接能力派生，未登记类型退原句（不露键名）。</summary>
    public static string ProviderEmptyHintText(string type)
        => ProviderCapabilities.Find(type) is { } capability
            ? capability.DescribeEmpty()
            : Get($"provider.empty.{type}") is { } text && !text.StartsWith("provider.empty.", StringComparison.Ordinal)
                ? text
                : Get("provider.empty.default");

    // —— 能力声明驱动 UI 文案（P1-4）：token → 短文案片段，UiStrings 动态 accessor ——
    /// <summary>能读到什么（capability.reads.{token}）；未登记 token 退通用 data 句。</summary>
    public static string CapabilityReads(string token)
        => Get($"capability.reads.{token}") is { } text && !text.StartsWith("capability.reads.", StringComparison.Ordinal)
            ? text
            : Get("capability.reads.default");
    /// <summary>凭据种类（capability.credential.{kind}）；未登记 token 退通用 credentials 句。</summary>
    public static string CapabilityCredential(string kind)
        => Get($"capability.credential.{kind}") is { } text && !text.StartsWith("capability.credential.", StringComparison.Ordinal)
            ? text
            : Get("capability.credential.default");
    /// <summary>降级档（capability.fallback.{tier}）；未登记 token 退通用 fallback 句。</summary>
    public static string CapabilityFallback(string tier)
        => Get($"capability.fallback.{tier}") is { } text && !text.StartsWith("capability.fallback.", StringComparison.Ordinal)
            ? text
            : Get("capability.fallback.default");

    // —— 设置页导航壳（I18N-SETTINGS-1 批 3：窗口标题/左栏计数头/搜索框/分组头/读屏名/模块名与副标题）——
    /// <summary>左栏模块名（nav.module.{key}.name）；未登记键退键名本身（不露键名）。</summary>
    public static string NavModuleName(string key)
        => Get($"nav.module.{key}.name") is { } text && !text.StartsWith("nav.module.", StringComparison.Ordinal) ? text : key;
    /// <summary>左栏模块副标题：provider 键走能力 token 派生，其余键取 nav.module.{key}.subtitle；未登记退空串。</summary>
    public static string NavModuleSubtitle(string key)
        => ProviderCapabilities.Find(key) is { } capability
            ? capability.DescribeSubtitle()
            : Get($"nav.module.{key}.subtitle") is { } text && !text.StartsWith("nav.module.", StringComparison.Ordinal)
                ? text
                : "";

    // —— V2-SOURCES-1 / V2-STYLE-1 / V2-COMPONENTS-1：v2 设置页（数据来源/组件样式/能力对照）——

    // —— V2-ALL-PAGES-1 / V2-STAGE-1 ——

    // —— I18N-SETTINGS-1 批 4：设置页正文 + Core 刷新/去向/目录词（调用点不散字符串键；含 {n} 槽位的为方法） ——
    // 常规页 + 热键反馈
    // 刷新间隔档位与人话描述（Core PollIntervalOptions / RefreshIntervalResolver）
    // 组件去向（Core ComponentPlacement）
    // 组件中心目录（Core ComponentCenterCatalog）
    // 组件中心页 + 岛区
    // 关于区
    // 导入导出
    // 桌面显示页
    // 外观页（主题/配色/级别色/动效/额度显示/密度）
    // V2「整体节奏」三行专用词（原型 §343-345）
    // 组件实例面：尺寸档/桌面布局/组件树编辑器
    /// <summary>级别色名（page.theme.color.{key}：info/success/warning/error/critical/offline）；未登记键退键名本身。</summary>
    public static string PageThemeColorName(string key)
        => Get($"page.theme.color.{key}") is { } text && !text.StartsWith("page.theme.color.", StringComparison.Ordinal) ? text : key;
    /// <summary>组件中心类别名（catalog.category.{category}）；未登记键退键名本身（不露键名）。</summary>
    public static string CatalogCategoryName(string category)
        => Get($"catalog.category.{category}") is { } text && !text.StartsWith("catalog.category.", StringComparison.Ordinal) ? text : category;
    /// <summary>桌面列状态短句（placement.label.{state}）；未知状态退 Unknown。</summary>
    public static string PlacementDesktopLabel(string state)
        => Get($"placement.label.{state}") is { } text && !text.StartsWith("placement.label.", StringComparison.Ordinal) ? text : Get("placement.label.unknown");
    /// <summary>悬浮岛列状态短句（placement.label.{state}）；未知状态退 Unknown。</summary>
    public static string PlacementIslandLabel(string state)
        => Get($"placement.label.{state}") is { } text && !text.StartsWith("placement.label.", StringComparison.Ordinal) ? text : Get("placement.label.unknown");

    // —— I18N-SETTINGS-1 批 5a：组件中心窗 + 展示模板/样式推荐/类型短名 + 详情窗 + 渲染诊断 + 托盘气泡（含 {n} 槽位的为方法） ——
    // 组件中心窗：窗题/栏头/副题
    // 组件中心窗：预览
    // 组件中心窗：样式清单/表单/按钮/继承态/反馈
    // 组件中心窗：下拉选项
    // 组件中心窗：参数标签
    // 组件中心窗：样例值
    // 组件中心窗：12 类目录名/说明
    // 展示模板（Core DisplayTemplates / DisplayTemplateKinds）
    // 样式推荐能力摘要（Core WidgetStyleAdvice）
    // 组件类型短名（Core WidgetTypeNames）
    // 详情窗
    // 组件面渲染诊断 + tile 首态 + 悬浮形态迁移提示
    // GitHub Device Flow 失败句
    // 托盘气泡
    /// <summary>组件中心 12 类目录名/说明（gallery.kind.{type}.name|desc）；未登记键退类型键本身。</summary>
    public static string GalleryKindName(string type)
        => Get($"gallery.kind.{type}.name") is { } text && !text.StartsWith("gallery.kind.", StringComparison.Ordinal) ? text : type;
    public static string GalleryKindDesc(string type)
        => Get($"gallery.kind.{type}.desc") is { } text && !text.StartsWith("gallery.kind.", StringComparison.Ordinal) ? text : type;
    /// <summary>展示模板名/说明（display.template.{id}.name|desc）；未登记 Id 退 Id 本身。</summary>
    public static string DisplayTemplateName(string id)
        => Get($"display.template.{id}.name") is { } text && !text.StartsWith("display.template.", StringComparison.Ordinal) ? text : id;
    public static string DisplayTemplateDesc(string id)
        => Get($"display.template.{id}.desc") is { } text && !text.StartsWith("display.template.", StringComparison.Ordinal) ? text : id;
    /// <summary>模板参数标签（display.param.{labelKey}）；未登记键退键本身。</summary>
    public static string DisplayParamLabel(string labelKey)
        => Get($"display.param.{labelKey}") is { } text && !text.StartsWith("display.param.", StringComparison.Ordinal) ? text : labelKey;
    /// <summary>能力词名（display.kind.{kind}）；未认词表回原词。</summary>
    public static string DisplayKindName(string kind)
        => Get($"display.kind.{kind}") is { } text && !text.StartsWith("display.kind.", StringComparison.Ordinal) ? text : kind;
    /// <summary>组件类型短名（type.short.{prefix}）；未登记前缀回前缀本身（调用方再退类型尾段）。</summary>
    public static string TypeShortName(string prefix)
        => Get($"type.short.{prefix}") is { } text && !text.StartsWith("type.short.", StringComparison.Ordinal) ? text : prefix;
    // —— 批 5b：组件类型/字段描述符（向导类型下拉、字段表单、占位）——
    /// <summary>组件类型显示名（widget.type.{type}）；未登记类型退类型 Id 本身。</summary>
    public static string WidgetTypeDisplayName(string type)
        => Get($"widget.type.{type}") is { } text && !text.StartsWith("widget.type.", StringComparison.Ordinal) ? text : type;
    /// <summary>组件字段标签（widget.field.{type}.{key}）；未登记键退键本身。</summary>
    public static string WidgetFieldLabel(string labelKey)
        => Get($"widget.field.{labelKey}") is { } text && !text.StartsWith("widget.field.", StringComparison.Ordinal) ? text : labelKey;
    /// <summary>组件字段占位（widget.fieldph.{type}.{key}）；未登记键返 null（App 侧保留 ?? 兜底）。</summary>
    public static string? WidgetFieldPlaceholder(string placeholderKey)
        => Get($"widget.fieldph.{placeholderKey}") is { } text && !text.StartsWith("widget.fieldph.", StringComparison.Ordinal) ? text : null;
    private static string Format(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, Get(key), args);
}
