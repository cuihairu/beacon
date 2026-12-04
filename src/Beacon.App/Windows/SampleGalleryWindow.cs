using System.Globalization;
using Beacon.App.Components;
using Beacon.App.Infrastructure;
using Beacon.App.Services;
using Beacon.Core.Json;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Beacon.App.Windows;

/// <summary>
/// 组件中心（原静态组件示例页改造）：12 个声明式组件类型的「选 → 调 → 用」单一闭环——
/// 左列类型目录（点击切换），中列实时预览 + 生成 JSON（渲染走 ComponentSurfaceRenderer
/// 与真实面同一条链，所见即所得；预览盒定高，换参数不挤挪周边内容），右列参数表单
/// （按类型声明可编辑属性、通用控件渲染；改参数只重渲预览不重建表单，输入不丢焦点）。
/// 产出口径与设置页「组件树 JSON」框同构（surface 键 → 树根）——「载入组件树编辑器」
/// 把当前组件推进设置页编辑器，仍走既有单一保存链（SaveComponentTree 前置校验 +
/// UpsertWidget 二次防呆），本窗不新增写入路径。配色口径同 DetailWindow（暗色静态）。
/// 2026-10-18 评审 P0/P1 双模式：组件行「展示样式」带入该组件真实状态定向打开——预览即真实
/// 数据、左列为按数据能力筛选的展示模板（DisplayTemplates，bar/ring/number/pool/statusline）、
/// 应用面可选 tile/row/detail、应用一步落盘即时重渲；关于区入口保持静态工具箱语义（12 类
/// 目录 + 参数表单所见即调所得，高级组合走树编辑器）。
/// 2026-10-27 评审 P0/P1 能力闭环：定向模式由目标组件（targetWidgetId）决定而非状态有无——
/// 空状态/首取数前照常定向（列表按类型能力 DataKinds 列全，不把「这次没值」当「不支持」）；
/// 预览订阅状态事件实时重渲；模板参数滑杆表单（Build(overrides) + 恢复回填）；样式恢复
/// 反解（Identify）不再默认横条；「恢复传统渲染」兜底；关键控件带 style-* AutomationId（CI）。
/// I18N-SETTINGS-1 批 5a：窗题/栏头/副题/预览/样式行/表单/下拉选项/按钮/反馈全部经 UiStrings
/// gallery.* 取词（目录与属性表改计算属性，建窗时按当前语言解析；AutomationId 仍为语言无关稳定键）。
/// </summary>
internal sealed class SampleGalleryWindow : Window
{
    // 与 DetailWindow 同口径：设计值 DIP，Loaded 后按内容实测 + DPI/非客户区补差（DpiLayoutMath）。
    private const double CenterWidthDips = 860;
    private const double CenterMinHeightDips = 460;
    private const double CenterMaxHeightDips = 780;

    private const double CatalogColumnDips = 168;
    private const double PreviewColumnDips = 300;

    /// <summary>参数控件形态：文本 / 字号档 / 色调令牌 / 严重度枚举 / 间距令牌 / 数值滑杆。</summary>
    private enum PropKind { Text, Size, Tone, Severity, Spacing, Slider }

    /// <summary>可编辑属性声明：类型词汇的「可调什么」单源（Default 同时是初值与空值语义缺省）。</summary>
    private sealed record PropSpec(string Key, string Label, PropKind Kind, string Default, double Min = 0, double Max = 1);

    private sealed record CatalogEntry(string Type, string Name, string Desc);

    /// <summary>类型目录（键即 ComponentSurfaceRenderer.Registry 词汇，顺序即展示序）；名/说明经 UiStrings
    /// gallery.kind.{type}.* 取词——计算属性，每次访问按当前语言解析（批 5a）。</summary>
    private static CatalogEntry[] Catalog =>
    [
        new("text", UiStrings.GalleryKindTextName, UiStrings.GalleryKindTextDesc),
        new("sectionlabel", UiStrings.GalleryKindSectionlabelName, UiStrings.GalleryKindSectionlabelDesc),
        new("metric", UiStrings.GalleryKindMetricName, UiStrings.GalleryKindMetricDesc),
        new("keyvalue", UiStrings.GalleryKindKeyvalueName, UiStrings.GalleryKindKeyvalueDesc),
        new("progress", UiStrings.GalleryKindProgressName, UiStrings.GalleryKindProgressDesc),
        new("statusdot", UiStrings.GalleryKindStatusdotName, UiStrings.GalleryKindStatusdotDesc),
        new("badge", UiStrings.GalleryKindBadgeName, UiStrings.GalleryKindBadgeDesc),
        new("divider", UiStrings.GalleryKindDividerName, UiStrings.GalleryKindDividerDesc),
        new("actionbutton", UiStrings.GalleryKindActionbuttonName, UiStrings.GalleryKindActionbuttonDesc),
        new("row", UiStrings.GalleryKindRowName, UiStrings.GalleryKindRowDesc),
        new("column", UiStrings.GalleryKindColumnName, UiStrings.GalleryKindColumnDesc),
        new("card", UiStrings.GalleryKindCardName, UiStrings.GalleryKindCardDesc),
    ];

    /// <summary>类型 → 可编辑属性（when 条件对所有类型通用，表单构建时统一追加）。标签/样例值经 UiStrings
    /// gallery.prop.* / gallery.sample.* 取词——计算属性，建表单时按当前语言解析（批 5a）。</summary>
    private static Dictionary<string, PropSpec[]> PropSchema => new(StringComparer.OrdinalIgnoreCase)
    {
        ["text"] =
        [
            new("text", UiStrings.GalleryPropText, PropKind.Text, "GLM · ¥110.00"),
            new("size", UiStrings.GalleryPropFontSize, PropKind.Size, "body"),
            new("tone", UiStrings.GalleryPropTone, PropKind.Tone, ""),
        ],
        ["sectionlabel"] = [new("text", UiStrings.GalleryPropLabel, PropKind.Text, UiStrings.GallerySampleUsage)],
        ["metric"] =
        [
            new("value", UiStrings.GalleryPropValue, PropKind.Text, "72"),
            new("unit", UiStrings.GalleryPropUnit, PropKind.Text, "GB"),
            new("fontSize", UiStrings.GalleryPropFontSize, PropKind.Slider, "20", 12, 40),
        ],
        ["keyvalue"] =
        [
            new("key", UiStrings.GalleryPropLabel, PropKind.Text, "repo"),
            new("value", UiStrings.GalleryPropPlainValue, PropKind.Text, "cuihairu/beacon"),
        ],
        ["progress"] =
        [
            new("progress", UiStrings.GalleryPropProgress, PropKind.Slider, "0.52", 0, 1),
            new("width", UiStrings.GalleryPropWidth, PropKind.Slider, "220", 40, 320),
        ],
        ["statusdot"] =
        [
            new("severity", UiStrings.GalleryPropSeverity, PropKind.Severity, "success"),
            new("size", UiStrings.GalleryPropSize, PropKind.Slider, "8", 4, 24),
        ],
        ["badge"] =
        [
            new("text", UiStrings.GalleryPropText, PropKind.Text, "3"),
            new("tone", UiStrings.GalleryPropTone, PropKind.Tone, "bad"),
        ],
        ["divider"] = [],
        ["actionbutton"] =
        [
            new("text", UiStrings.GalleryPropButtonText, PropKind.Text, UiStrings.GallerySampleOpenDocs),
            new("data-action", UiStrings.GalleryPropActionId, PropKind.Text, "open-quota-doc"),
        ],
        ["row"] = [new("gap", UiStrings.GalleryPropGap, PropKind.Spacing, "md")],
        ["column"] = [new("gap", UiStrings.GalleryPropGap, PropKind.Spacing, "md")],
        ["card"] = [new("pad", UiStrings.GalleryPropPadding, PropKind.Spacing, "md")],
    };

    private readonly UiPalette _palette;
    private readonly Brush _heading = new SolidColorBrush(Microsoft.UI.Colors.White);
    private readonly Brush _body = new SolidColorBrush(SeverityPalette.Rgb(255, 226, 232, 240));
    private readonly Brush _muted = new SolidColorBrush(SeverityPalette.Rgb(255, 148, 163, 184));
    private readonly Brush _surface = new SolidColorBrush(SeverityPalette.Rgb(30, 30, 30, 34));
    private readonly Brush _hairline = new SolidColorBrush(SeverityPalette.Rgb(255, 48, 54, 61));
    private readonly Func<ComponentDescriptor, string>? _applyToSettings;
    private readonly Func<ComponentDescriptor, string, string>? _applyTargeted; // 定向模式（树根, 面）→ 反馈
    private readonly Func<string, string>? _resetTargeted; // 定向模式「恢复此处默认」回调（面）→ 反馈（SET-UX-06：只清选中位置）
    private readonly Func<string, string?>? _surfaceStyleName; // 定向模式各面已设样式名（null=未单独设置，继承态显示用）
    private readonly Action? _openIslandCenter; // 「打开组件中心对照」跳转（岛收起行不走样式树）
    private readonly string? _targetWidgetId; // 定向模式目标组件（null=通用工具箱；空状态也定向，评审 P0 断链修复）
    private readonly IReadOnlySet<string>? _dataKinds; // 类型级数据能力（评审 P1 语义描述，空=未声明回退当前值）
    private readonly DisplayTemplates.DisplayTemplate? _restoreTemplate; // 样式恢复：已存模板（评审 P0）

    private WidgetState? _targetState; // 定向模式：预览用真实状态（可空——空状态等待数据）；随状态事件刷新
    private IDisposable? _stateSubscription; // 关闭即退订（实时预览，评审 P1）

    private string _selectedType = "text";
    private Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private string _templateId = "bar"; // 定向模式当前模板（ctor 恢复已存身份或按能力筛选首项）
    private string _applySurface = "tile"; // 定向模式应用面（tile/row/detail，评审 P1；_surface 已是画刷名）
    private readonly Dictionary<string, string> _paramValues = new(StringComparer.OrdinalIgnoreCase); // 定向模式模板参数（评审 P1 表单）

    private ListView _catalogList = null!;
    private StackPanel _previewHost = null!;
    private StackPanel _formHost = null!;
    private TextBox _jsonBox = null!;
    private TextBlock _jsonHeader = null!;
    private TextBlock _formHeader = null!;
    private TextBlock _feedback = null!;
    private TextBlock _previewCaption = null!;
    private TextBlock _inheritanceCaption = null!; // 继承态行（跟随默认 / 此处已单独设置 · X；SET-UX-06）
    private TextBlock _catalogCaption = null!; // 清单副题（能力摘要 + 应用面过滤口径；切位置须刷新）
    private Button _applyButton = null!; // 应用按钮（文案随所选位置变化：应用到桌面 / 应用到看板状态行 / …）

    /// <param name="applyToSettings">「载入组件树编辑器」回调：推进设置页编辑器，返回反馈文案（✗ 前缀=失败）。</param>
    /// <param name="targetWidgetId">定向模式目标组件 Id（非 null 即定向——空状态/首取数前照常定向，
    /// 评审 P0 断链修复：模式由目标组件决定，不由状态有无决定）。</param>
    /// <param name="targetState">定向模式当前状态（可空：null=等待数据；预览随状态事件刷新）。</param>
    /// <param name="applyTargeted">定向模式应用回调（树根, 面）→ 反馈文案；与 targetWidgetId 成对传入。</param>
    /// <param name="resetTargeted">定向模式「恢复此处默认」回调（面）→ 反馈文案（SET-UX-06：只清选中位置，其余面保留）。</param>
    /// <param name="surfaceStyleName">定向模式各面已设样式名查询（面 → 模板名/「自定义树」——设置页按当前语言取名，null=未单独设置；SET-UX-06 继承态行）。</param>
    /// <param name="openIslandCenter">「打开组件中心对照」回调（岛收起行不走样式树；可空=不显示跳转）。</param>
    /// <param name="restoreTemplateId">样式恢复：当前已存模板 Id（null=按能力筛选首项）。</param>
    /// <param name="restoreSurface">样式恢复：当前已存面（默认 tile）。</param>
    /// <param name="restoreRootJson">样式恢复：当前已存树 JSON（参数表单回填；null=无树）。</param>
    /// <param name="dataKinds">类型级数据能力（WidgetTypeDescriptor.DataKinds；null=未声明，按当前值推断）。</param>
    public SampleGalleryWindow(
        BeaconRuntime runtime,
        Action? closed = null,
        Func<ComponentDescriptor, string>? applyToSettings = null,
        string? targetWidgetId = null,
        WidgetState? targetState = null,
        Func<ComponentDescriptor, string, string>? applyTargeted = null,
        Func<string, string>? resetTargeted = null,
        Func<string, string?>? surfaceStyleName = null,
        Action? openIslandCenter = null,
        string? restoreTemplateId = null,
        string restoreSurface = "tile",
        string? restoreRootJson = null,
        IReadOnlySet<string>? dataKinds = null)
    {
        _applyToSettings = applyToSettings;
        _applyTargeted = applyTargeted;
        _resetTargeted = resetTargeted;
        _surfaceStyleName = surfaceStyleName;
        _openIslandCenter = openIslandCenter;
        _targetWidgetId = targetWidgetId;
        _dataKinds = dataKinds;
        _targetState = targetState;
        _applySurface = restoreSurface is "row" or "detail" ? restoreSurface : "tile";
        _restoreTemplate = restoreTemplateId is null ? null : DisplayTemplates.Match(restoreTemplateId).FirstOrDefault();
        var targeted = targetWidgetId is not null;
        if (targeted)
        {
            _templateId = _restoreTemplate?.Id
                ?? DisplayTemplates.Compatible(dataKinds, targetState).FirstOrDefault()?.Id
                ?? DisplayTemplates.All.First(template => !template.RequiresProgress).Id;
            PrefillParamValues(_restoreTemplate, restoreRootJson); // 参数表单回填已存值（评审 P0 恢复）
        }
        _palette = new UiPalette(runtime.Config); // 档位/状态色同正式窗解析链

        Title = UiStrings.GalleryWindowTitle;
        Content = BuildContent();
        ((FrameworkElement)Content).Loaded += OnContentLoaded;
        // B-601 同款 ESC 键盘关闭：画廊窗此前无任何键盘关闭路径（2026-11-26 imac 键盘走查发现，
        // QuickPanelWindow.cs 先例；global:: 限定防 Beacon.App.Windows 遮蔽 Windows 根命名空间）
        var escape = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = global::Windows.System.VirtualKey.Escape };
        escape.Invoked += (_, _) => Close();
        ((FrameworkElement)Content).KeyboardAccelerators.Add(escape);
        if (targeted)
        {
            // 实时预览（评审 P1）：订阅该组件状态事件，到站即重渲（UI 线程回本窗 DispatcherQueue）
            _stateSubscription = runtime.Bus.Subscribe<Beacon.Core.Events.WidgetStateChanged>(evt =>
                DispatcherQueue.EnqueueGuarded(() =>
                {
                    if (string.Equals(evt.State.WidgetId, targetWidgetId, StringComparison.Ordinal))
                    {
                        _targetState = evt.State;
                        RefreshPreviewAndJson();
                        UpdatePreviewCaption();
                    }
                }));
        }
        Closed += (_, _) =>
        {
            _stateSubscription?.Dispose();
            closed?.Invoke();
        };
        Services.AppIcon.Apply(AppWindow, runtime.Logger);
    }

    /// <summary>样式恢复参数回填：已存树同名 Props → 参数表单初值（只回填声明参数键，其余忽略）。</summary>
    private void PrefillParamValues(DisplayTemplates.DisplayTemplate? template, string? rootJson)
    {
        if (template is null || string.IsNullOrEmpty(rootJson))
        {
            return;
        }
        ComponentDescriptor? root;
        try
        {
            root = BeaconJson.Deserialize<ComponentDescriptor>(rootJson);
        }
        catch (Exception)
        {
            return; // 解析失败不回填（表单走默认值；保存链另有校验）
        }
        if (root is null)
        {
            return;
        }
        foreach (var key in template.Parameters.Keys)
        {
            if (FindProp(root, key) is { } value)
            {
                _paramValues[key] = value;
            }
        }
    }

    private static string? FindProp(ComponentDescriptor node, string key)
    {
        if (node.Props.TryGetValue(key, out var value))
        {
            return value;
        }
        foreach (var child in node.Children)
        {
            if (child is not null && FindProp(child, key) is { } found)
            {
                return found;
            }
        }
        return null;
    }

    private void OnContentLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var dpi = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
        var content = (FrameworkElement)Content;
        content.Measure(new global::Windows.Foundation.Size(CenterWidthDips, double.PositiveInfinity));
        var (chromeWidth, chromeHeight) = NativeMethods.ChromeSizePx(hwnd);
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32
        {
            Width = DpiLayoutMath.ToPx(CenterWidthDips, dpi) + chromeWidth,
            Height = DpiLayoutMath.ClampedHeightPx(content.DesiredSize.Height, CenterMinHeightDips, CenterMaxHeightDips, dpi) + chromeHeight,
        });
    }

    /// <summary>定向模式判定（评审 P0 断链修复）：由目标组件决定，不由状态有无决定——
    /// 空状态/首取数前照常是定向模式（列表按类型能力列样式、应用按钮在位）。</summary>
    private bool IsTargeted => _targetWidgetId is not null;

    private UIElement BuildContent()
    {
        var root = new Grid { Padding = new Thickness(16, 14, 16, 14) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(CatalogColumnDips) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PreviewColumnDips) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // —— 左列：定向模式 = 展示样式（模板按类型数据能力筛选，评审 P1）；通用模式 = 组件类型目录 ——
        var catalog = new StackPanel { Spacing = 8 };
        catalog.Children.Add(new TextBlock
        {
            Text = IsTargeted ? UiStrings.GalleryCatalogStyles : UiStrings.GalleryCatalogComponents,
            FontSize = DesignTokens.FontHeader,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = _heading,
        });
        _catalogCaption = ComponentText.Caption(CatalogCaption(), _muted);
        catalog.Children.Add(_catalogCaption);

        _catalogList = new ListView { IsItemClickEnabled = true, Height = 452 };
        AutomationProperties.SetAutomationId(_catalogList, "style-catalog-list");
        if (!IsTargeted)
        {
            foreach (var entry in Catalog)
            {
                var line = new StackPanel { Spacing = 1 };
                line.Children.Add(new TextBlock { Text = entry.Name, FontSize = DesignTokens.FontBody, Foreground = _body });
                line.Children.Add(new TextBlock { Text = entry.Type, FontSize = DesignTokens.FontCaption, Foreground = _muted });
                _catalogList.Items.Add(new ListViewItem { Content = line, Tag = entry.Type, Padding = new Thickness(8, 5, 8, 5) });
            }
        }
        else
        {
            // SET-UX-05（2026-11-24 原型落地批2）：全量模板上列——兼容项在前（首个=推荐档），
            // 不兼容项殿后置灰并直显 CanApply 原因（不再静默剔除：为什么没有进度样式要看得见）。
            PopulateStyleCatalog(_applySurface);
        }
        _catalogList.ItemClick += OnCatalogItemClicked;
        // ItemClick 依赖完整指针语义：合成输入（CI SendInput）只翻选中位不触发该事件（run 40560895375
        // 实证：条目选中高亮但表单仍是旧模板）。SelectionChanged 对两种输入都成立，由它兜底驱动切换；
        // 两条路在 OnCatalogSelectionChanged 以「目标已是该键」幂等跳过，不会双清参数。
        _catalogList.SelectionChanged += OnCatalogSelectionChanged;
        catalog.Children.Add(_catalogList);
        Grid.SetColumn(catalog, 0);
        root.Children.Add(catalog);

        // —— 中列：实时预览（定高盒，换参数不挤挪）+ 生成 JSON ——
        var preview = new StackPanel { Spacing = 8 };
        preview.Children.Add(new TextBlock
        {
            Text = UiStrings.GalleryPreviewTitle,
            FontSize = DesignTokens.FontHeader,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = _heading,
        });
        _previewHost = new StackPanel { Spacing = 6 };
        var previewBox = new Border
        {
            Background = _surface,
            BorderBrush = _hairline,
            BorderThickness = new Thickness(1),
            CornerRadius = DesignTokens.RadiusCard,
            Padding = new Thickness(12),
            MinHeight = 176,
            Child = new ScrollViewer
            {
                Content = _previewHost,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            },
        };
        // Border 只设 AutomationId 不进 UIA 树：必须补 SetName 造 peer（CI 读预览区文本要过它）
        AutomationProperties.SetAutomationId(previewBox, "style-preview");
        AutomationProperties.SetName(previewBox, UiStrings.GalleryPreviewA11yName);
        preview.Children.Add(previewBox);
        _previewCaption = ComponentText.Caption(PreviewCaptionText(), _muted);
        preview.Children.Add(_previewCaption);
        _jsonHeader = new TextBlock
        {
            FontSize = DesignTokens.FontSubtitle,
            Foreground = _heading,
        };
        preview.Children.Add(_jsonHeader);
        _jsonBox = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 168,
            FontFamily = new FontFamily("Consolas"),
            FontSize = DesignTokens.FontCaption,
        };
        AutomationProperties.SetAutomationId(_jsonBox, "style-json"); // CI：生成 JSON 读取口
        preview.Children.Add(_jsonBox);
        Grid.SetColumn(preview, 2);
        root.Children.Add(preview);

        // —— 右列：参数表单（选类型时整建；改参数只重渲，不丢输入焦点）+ 载入动作 ——
        var editor = new StackPanel { Spacing = 8 };
        _formHeader = new TextBlock
        {
            FontSize = DesignTokens.FontHeader,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = _heading,
        };
        editor.Children.Add(_formHeader);

        _formHost = new StackPanel { Spacing = 2 };
        editor.Children.Add(new ScrollViewer
        {
            Content = _formHost,
            Height = 330,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });

        _feedback = new TextBlock
        {
            FontSize = DesignTokens.FontCaption,
            Foreground = _muted,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 32, // 预留两行，反馈出现/消失不推挤下方按钮
        };
        AutomationProperties.SetAutomationId(_feedback, "style-feedback"); // CI：应用/恢复反馈读取口
        editor.Children.Add(_feedback);

        var apply = new Button
        {
            Content = IsTargeted ? UiStrings.GalleryApplyTo(SurfaceLabel(_applySurface)) : UiStrings.GalleryApplyLoadEditor, // SET-UX-06：文案随位置变
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetAutomationId(apply, "style-apply"); // CI：应用动作
        AutomationProperties.SetHelpText(apply, "button.style.apply"); // P0-2：语言无关语义键，文案改版不影响断言
        _applyButton = apply;
        apply.Click += OnApplyToSettings;
        editor.Children.Add(apply);
        if (IsTargeted)
        {
            // 恢复此处默认（SET-UX-06，评审 P1 兜底收口）：只清当前选中位置，其余位置保留；反馈经 _feedback。
            var reset = new Button
            {
                Content = UiStrings.GalleryResetHere,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, DesignTokens.Space6, 0, 0),
            };
            AutomationProperties.SetAutomationId(reset, "style-reset"); // CI：恢复动作
            reset.Click += OnResetTargeted;
            editor.Children.Add(reset);
        }
        editor.Children.Add(ComponentText.Caption(
            IsTargeted ? UiStrings.GalleryNoteTargeted : UiStrings.GalleryNoteGeneric,
            _muted));
        Grid.SetColumn(editor, 4);
        root.Children.Add(editor);

        // 初始态一次建齐（字段就位后）
        SelectCatalogItem(IsTargeted ? _templateId : _selectedType);
        BuildForm();
        RefreshPreviewAndJson();
        return root;
    }

    private void OnCatalogItemClicked(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not ListViewItem { Tag: string key })
        {
            return;
        }
        if (!IsTargeted)
        {
            _selectedType = key; // 通用模式：组件类型
        }
        else
        {
            // 定向模式：切模板 → 参数表单回该模板声明默认（评审 P1：恢复只作用于初始已存模板，切走即换基线）
            _templateId = key;
            _paramValues.Clear();
        }
        SelectCatalogItem(key);
        BuildForm();
        RefreshPreviewAndJson();
    }

    /// <summary>
    /// 选中兜底驱动：ItemClick 不触发的输入路径（合成点击只改选中位）由 SelectionChanged 接管切换。
    /// 初始预选与「ItemClick 先到」都命中幂等守卫直接返回——恢复流预填参数不被误清。
    /// </summary>
    private void OnCatalogSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_catalogList.SelectedItem is not ListViewItem { Tag: string key })
        {
            return;
        }
        if (IsTargeted)
        {
            if (string.Equals(_templateId, key, StringComparison.Ordinal))
            {
                return;
            }
            _templateId = key;
            _paramValues.Clear();
        }
        else
        {
            if (string.Equals(_selectedType, key, StringComparison.Ordinal))
            {
                return;
            }
            _selectedType = key;
        }
        BuildForm();
        RefreshPreviewAndJson();
    }

    /// <summary>恢复此处默认（SET-UX-06，评审 P1 兜底收口）：只清当前选中位置，其余位置保留。</summary>
    private void OnResetTargeted(object sender, RoutedEventArgs e)
    {
        if (_resetTargeted is null)
        {
            Feedback(UiStrings.GalleryFeedbackNotWiredTargeted, error: true);
            return;
        }
        var message = _resetTargeted(_applySurface);
        Feedback(message, error: message.StartsWith('✗'));
        RefreshInheritanceCaption(); // 清完即回「跟随默认样式」（继承态行与落盘态一致）
    }

    private string CatalogCaption()
    {
        if (!IsTargeted)
        {
            return UiStrings.GalleryCaptionGeneric;
        }
        // SET-UX-05：能力摘要单源（WidgetStyleAdvice.CapabilityNote）——按类型声明能力给一句说明，
        // 置灰原因在条目行内直显，副题不再复述「有没有百分比」的二分口径。
        var capability = _targetState is null
            ? UiStrings.GalleryCaptionWaiting(WidgetStyleAdvice.CapabilityNote(_dataKinds))
            : WidgetStyleAdvice.CapabilityNote(_dataKinds);
        // SET-UX-ROW-2：清单是「能力 + 应用面」双维度筛选，副题把面口径也讲明（切位置=清单跟着变）
        return UiStrings.GalleryCaptionFiltered(capability, SurfaceLabel(_applySurface));
    }

    private string PreviewCaptionText()
    {
        if (!IsTargeted)
        {
            return UiStrings.GalleryPreviewCaptionGeneric;
        }
        return _targetState is null
            ? UiStrings.GalleryPreviewCaptionWaiting
            : UiStrings.GalleryPreviewCaptionLive;
    }

    private void UpdatePreviewCaption()
    {
        if (_previewCaption is not null)
        {
            _previewCaption.Text = PreviewCaptionText();
        }
    }

    private void SelectCatalogItem(string type)
    {
        foreach (var item in _catalogList.Items)
        {
            if (item is ListViewItem { Tag: string tag } && string.Equals(tag, type, StringComparison.Ordinal))
            {
                _catalogList.SelectedItem = item;
                return;
            }
        }
    }

    /// <summary>定向模式样式清单填充（SET-UX-05 + SET-UX-ROW-2 面维度）：按「类型数据能力 + 应用面」
    /// 给全量模板上列——兼容项在前（首个=推荐档），不兼容项殿后置灰并直显 CanApply 原因（不再静默
    /// 剔除：为什么该位置没有某个样式要看得见）。清 Items 重建，是切位置重列的单一入口。</summary>
    private void PopulateStyleCatalog(string surface)
    {
        _catalogList.Items.Clear();
        foreach (var advice in WidgetStyleAdvice.List(_dataKinds, _targetState, surface))
        {
            var title = advice.Recommended ? UiStrings.GalleryStyleRecommended(advice.Name) : advice.Name;
            var line = new StackPanel { Spacing = 1 };
            line.Children.Add(new TextBlock { Text = title, FontSize = DesignTokens.FontBody, Foreground = _body });
            line.Children.Add(new TextBlock
            {
                Text = advice.Ok ? advice.Desc : UiStrings.GalleryStyleUnavailable(advice.Reason ?? ""),
                FontSize = DesignTokens.FontCaption,
                Foreground = _muted,
                TextWrapping = TextWrapping.Wrap,
            });
            var item = new ListViewItem { Content = line, Tag = advice.TemplateId, Padding = new Thickness(8, 5, 8, 5), IsEnabled = advice.Ok };
            AutomationProperties.SetAutomationId(item, $"style-item-{advice.TemplateId}"); // CI：样式条目定位（置灰行也带锚，取证可读原因）
            _catalogList.Items.Add(item);
        }
    }

    /// <summary>切应用位置时按该面适用性重列清单（SET-UX-ROW-2：切位置=清单跟着变）。当前模板对该面
    /// 不适用时落到首个可用项——表单/预览/应用按钮随之指向合法目标，不留「点了应用才报错」的死位。</summary>
    private void RefreshStyleCatalog()
    {
        if (!IsTargeted)
        {
            return;
        }
        PopulateStyleCatalog(_applySurface);
        if (_catalogCaption is not null)
        {
            _catalogCaption.Text = CatalogCaption(); // 副题带「按该面适用性过滤」口径，随位置改
        }
        if (_catalogList.SelectedItem is not ListViewItem { IsEnabled: true })
        {
            foreach (var item in _catalogList.Items)
            {
                if (item is ListViewItem { IsEnabled: true })
                {
                    _catalogList.SelectedItem = item;
                    break;
                }
            }
        }
    }

    /// <summary>参数表单整建（仅选择切换时；改参数走 OnParamChanged 只重渲预览）。
    /// 定向模式（评审 P1）= 模板说明 + 模板参数滑杆（声明键即表单行）+ 应用面选择；
    /// 通用模式 = 该类型的 Props 表单 + 通用 when 条件。</summary>
    private void BuildForm()
    {
        _formHost.Children.Clear();
        if (IsTargeted)
        {
            var template = TemplateOf(_templateId);
            _formHeader.Text = UiStrings.GalleryFormStyleHeader(template.Name);
            // SET-UX-06 位置优先（2026-11-24 原型落地批2）：应用位置置顶（桌面/看板状态行/详情各面
            // 独立设置），继承态紧随其下——先选「改哪里」，再看「当前是不是默认」。
            _formHost.Children.Add(ComponentText.Caption(UiStrings.GalleryFormSurfaceHeader, _muted));
            _formHost.Children.Add(SurfacePicker());
            _inheritanceCaption = ComponentText.Caption(InheritanceText(_applySurface), _muted);
            _formHost.Children.Add(_inheritanceCaption);
            _formHost.Children.Add(ComponentText.Caption(template.Desc, _muted));
            foreach (var (key, spec) in template.Parameters)
            {
                var sliderSpec = new PropSpec(key, spec.Label, PropKind.Slider,
                    _paramValues.TryGetValue(key, out var current) ? current : spec.Default,
                    spec.Min, spec.Max);
                var row = new Grid { Margin = new Thickness(0, 0, 0, DesignTokens.Space8) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var label = new TextBlock
                {
                    Text = spec.Label,
                    FontSize = DesignTokens.FontCaption,
                    Foreground = _muted,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(label, 0);
                row.Children.Add(label);
                var control = BuildControl(sliderSpec);
                Grid.SetColumn(control, 1);
                row.Children.Add(control);
                _formHost.Children.Add(row);
            }
            _formHost.Children.Add(ComponentText.Caption(UiStrings.GalleryFormSurfaceNote, _muted));
            if (_openIslandCenter is not null)
            {
                var islandLink = new HyperlinkButton
                {
                    Content = UiStrings.GalleryFormIslandLink,
                    Padding = new Thickness(0),
                };
                islandLink.Click += (_, _) => _openIslandCenter();
                _formHost.Children.Add(islandLink);
            }
            return;
        }

        var entry = Catalog.FirstOrDefault(item => string.Equals(item.Type, _selectedType, StringComparison.Ordinal))
            ?? Catalog[0];
        _formHeader.Text = UiStrings.GalleryFormParamHeader(entry.Name, entry.Type);
        _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var specs = new List<PropSpec>();
        if (PropSchema.TryGetValue(_selectedType, out var declared))
        {
            specs.AddRange(declared);
        }
        specs.Add(new PropSpec("when", UiStrings.GalleryPropWhen, PropKind.Text, ""));

        foreach (var spec in specs)
        {
            _values[spec.Key] = spec.Default;
            var row = new Grid { Margin = new Thickness(0, 0, 0, DesignTokens.Space8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var label = new TextBlock
            {
                Text = spec.Label,
                FontSize = DesignTokens.FontCaption,
                Foreground = _muted,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(label, 0);
            row.Children.Add(label);
            var control = BuildControl(spec);
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            _formHost.Children.Add(row);
        }
    }

    // 返回口径用 FrameworkElement：WinUI 的 Grid.SetColumn 只收 FrameworkElement（比 WPF 窄一档）。
    private FrameworkElement BuildControl(PropSpec spec)
    {
        return spec.Kind switch
        {
            PropKind.Size => BuildCombo(spec, [(UiStrings.GalleryOptBody, "body"), (UiStrings.GalleryOptCaption, "caption")]),
            PropKind.Tone => BuildCombo(spec, [(UiStrings.GalleryOptDefault, ""), (UiStrings.GalleryOptInfo, "info"), (UiStrings.GalleryOptOk, "ok"), (UiStrings.GalleryOptWarn, "warn"), (UiStrings.GalleryOptBad, "bad")]),
            PropKind.Severity => BuildCombo(spec, [(UiStrings.GalleryOptInfo, "info"), (UiStrings.GalleryOptSuccess, "success"), (UiStrings.GalleryOptWarn, "warning"), (UiStrings.GalleryOptError, "error"), (UiStrings.GalleryOptCritical, "critical")]),
            PropKind.Spacing => BuildCombo(spec, [(UiStrings.GalleryOptDefault, ""), (UiStrings.GalleryOptSm, "sm"), (UiStrings.GalleryOptMd, "md"), (UiStrings.GalleryOptLg, "lg")]),
            PropKind.Slider => BuildSlider(spec),
            _ => BuildTextBox(spec),
        };
    }

    private TextBox BuildTextBox(PropSpec spec)
    {
        var box = new TextBox { Text = spec.Default };
        box.TextChanged += (_, _) => OnParamChanged(spec, box.Text);
        return box;
    }

    private FrameworkElement BuildCombo(PropSpec spec, (string Display, string Value)[] options)
    {
        var combo = new ComboBox { MinWidth = 120 };
        foreach (var option in options)
        {
            combo.Items.Add(new ComboBoxItem { Content = option.Display, Tag = option.Value });
        }
        combo.SelectedIndex = IndexOfTag(combo, spec.Default);
        combo.SelectionChanged += (_, _) => OnParamChanged(spec, TagOf(combo));
        return combo;
    }

    private FrameworkElement BuildSlider(PropSpec spec)
    {
        var start = double.TryParse(spec.Default, CultureInfo.InvariantCulture, out var parsed)
            ? Math.Clamp(parsed, spec.Min, spec.Max)
            : spec.Min;
        var host = new StackPanel { Orientation = Orientation.Horizontal, Spacing = DesignTokens.Space6 };
        var slider = new Slider
        {
            Minimum = spec.Min,
            Maximum = spec.Max,
            StepFrequency = spec.Max - spec.Min <= 2 ? 0.01 : 1,
            Value = start,
            Width = 148,
        };
        var readout = new TextBlock
        {
            Text = FormatNumber(start),
            FontSize = DesignTokens.FontCaption,
            Foreground = _muted,
            VerticalAlignment = VerticalAlignment.Center,
        };
        slider.ValueChanged += (_, _) =>
        {
            readout.Text = FormatNumber(slider.Value);
            OnParamChanged(spec, slider.Value.ToString(CultureInfo.InvariantCulture));
        };
        host.Children.Add(slider);
        host.Children.Add(readout);
        return host;
    }

    private static string FormatNumber(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static int IndexOfTag(ComboBox combo, string tag)
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item && string.Equals(item.Tag?.ToString(), tag, StringComparison.Ordinal))
            {
                return i;
            }
        }
        return 0;
    }

    private static string TagOf(ComboBox combo)
        => combo.SelectedItem is ComboBoxItem item ? item.Tag?.ToString() ?? "" : "";

    /// <summary>参数变化：值落槽（空串=不写进 Props），预览与 JSON 同步重渲。
    /// 定向模式落模板参数表（生成器覆盖键），通用模式落表单静态树。</summary>
    private void OnParamChanged(PropSpec spec, string value)
    {
        if (IsTargeted)
        {
            _paramValues[spec.Key] = value;
        }
        else
        {
            _values[spec.Key] = value;
        }
        RefreshPreviewAndJson();
    }

    /// <summary>定向模式当前模板定义（未知 Id 回状态行——能力门槛最低的兜底）。</summary>
    private DisplayTemplates.DisplayTemplate TemplateOf(string id)
        => DisplayTemplates.Match(id).FirstOrDefault()
            ?? DisplayTemplates.All.First(template => !template.RequiresProgress);

    /// <summary>应用位置选择（评审 P1：同一数据在 tile/row/detail 各面可各选样式；SET-UX-06 位置优先
    /// + 位置化命名）。锚 style-surface-box / style-surface-{tile|row|detail} 不变（CI 依赖）。</summary>
    private FrameworkElement SurfacePicker()
    {
        var combo = new ComboBox { MinWidth = 150 };
        AutomationProperties.SetAutomationId(combo, "style-surface-box"); // CI：应用面选择
        foreach (var (label, value) in new[] { (UiStrings.GallerySurfaceOptionTile, "tile"), (UiStrings.GallerySurfaceOptionRow, "row"), (UiStrings.GallerySurfaceOptionDetail, "detail") })
        {
            var item = new ComboBoxItem { Content = label, Tag = value };
            AutomationProperties.SetAutomationId(item, $"style-surface-{value}"); // CI：Select-ComboItemById 候选锚
            combo.Items.Add(item);
        }
        combo.SelectedIndex = IndexOfTag(combo, _applySurface);
        combo.SelectionChanged += (_, _) =>
        {
            var previousSurface = _applySurface;
            _applySurface = TagOf(combo);
            // SET-UX-ROW-2：真切面才重列清单（构造期 SelectedIndex 赋值只置当前面，不重建——
            // 建期重建会清掉恢复流预填的选中位）。
            if (!string.Equals(previousSurface, _applySurface, StringComparison.Ordinal))
            {
                RefreshStyleCatalog();
            }
            UpdateApplyLabel(); // 应用按钮文案随位置变（应用到桌面 / 应用到看板状态行 / 应用到详情）
            RefreshInheritanceCaption(); // 继承态行随位置刷新
            RefreshPreviewAndJson();
        };
        return combo;
    }

    /// <summary>位置词汇的 UI 名（封闭三面直配）。</summary>
    private static string SurfaceLabel(string surface) => surface switch
    {
        "row" => UiStrings.GallerySurfaceRow,
        "detail" => UiStrings.GallerySurfaceDetail,
        _ => UiStrings.GallerySurfaceTile,
    };

    /// <summary>继承态行文案（SET-UX-06）：该位置已单独设置 → 「此处已单独设置 · 模板名/自定义树」；
    /// 未设置 → 「跟随默认样式」。样式名经设置页单源查询（Identify 反解）。</summary>
    private string InheritanceText(string surface)
        => _surfaceStyleName?.Invoke(surface) is { } name
            ? UiStrings.GalleryInheritSet(name)
            : UiStrings.GalleryInheritFollow;

    private void RefreshInheritanceCaption()
    {
        // SurfacePicker 构造期 SelectedIndex 赋值会同步触发 SelectionChanged——此时本行尚未建，
        // 空判跳过（建完后由 BuildForm 尾段赋初值，不依赖事件）。
        if (_inheritanceCaption is not null)
        {
            _inheritanceCaption.Text = InheritanceText(_applySurface);
        }
    }

    private void UpdateApplyLabel()
    {
        if (IsTargeted && _applyButton is not null)
        {
            _applyButton.Content = UiStrings.GalleryApplyTo(SurfaceLabel(_applySurface));
        }
    }

    private void RefreshPreviewAndJson()
    {
        var targeted = IsTargeted;
        var surface = targeted ? _applySurface : "tile";
        // 定向模式：模板生成器整树出（参数覆盖经 _paramValues，动态值经绑定注入）；通用模式：表单静态树
        var rootDescriptor = targeted
            ? TemplateOf(_templateId).Build(new Dictionary<string, string>(_paramValues, StringComparer.OrdinalIgnoreCase))
            : BuildDescriptor();
        var instance = new WidgetInstance
        {
            Id = "component-center",
            Type = "component-center",
            Surface = surface,
            Config = new Dictionary<string, string>(),
            Root = rootDescriptor,
        };
        // 渲染走真实链（同一注册表/同一绑定引擎口径）：所见即落盘后所得
        // 定向预览传真实状态（可空——空状态即「等待数据」占位，不给样例假值）；通用预览用中性样例
        var previewState = targeted ? _targetState : PreviewState();
        _previewHost.Children.Clear();
        var rendered = ComponentSurfaceRenderer.Render(instance, previewState, _palette);
        // P2-5：预览根挂稳定锚——根=模板 row 包装 [ring,text]（面无关恒宽扁），门量根行契约、环本体走 component-ring 锚。
        // 不设 Name：读数类模板的 UIA Name 就是可见百分比，覆盖会破坏既有文本断言。
        AutomationProperties.SetAutomationId(rendered, "style-preview-component");
        // 面板根（圆环/条带等的 Grid）非 Control 无自带 peer，只设 AutomationId 不进 UIA 树
        // （CI 47233938052 几何门实证；同 settings-left-splitter 先例）——非 TextBlock 根用
        // a11yName 强制创建 peer；读数模板根是 TextBlock（Name=可见读数），保持不设。
        if (rendered is not TextBlock)
        {
            AutomationProperties.SetName(rendered, UiStrings.GalleryPreviewA11yName);
        }
        _previewHost.Children.Add(rendered);
        // P2-5 修（CI 47269621715 红案）：子件锚（Ring host 的 component-ring）只设 Id 同样不建
        // peer 不进 UIA 树——根锚 47233938052 同坑第二案。落盘后补锚 peer：有 Id 无 Name 的
        // 非 TextBlock 子件补 a11y Name 强制创建（peer 携带已设 Id，CI 门按 Id 命中）；
        // 仅预览面生效，实机岛 UIA 树不受扰。
        ForceAnchoredPeerNames(rendered);

        _jsonHeader.Text = UiStrings.GalleryJsonHeader(surface);
        _jsonBox.Text = BeaconJson.Serialize(
            new Dictionary<string, ComponentDescriptor>(StringComparer.OrdinalIgnoreCase) { [surface] = rootDescriptor },
            indented: true);
    }

    /// <summary>预览子树锚 peer 补齐（47269621715）：遍历可视树，非 TextBlock 且有 AutomationId
    /// 无 Name 的子件补 a11y Name 强制建 peer（只挂 Id 不进 UIA 树——非 Control 面板两案实证）；
    /// 读数 TextBlock（Name=可见读数）与未挂锚的面板不动。</summary>
    private static void ForceAnchoredPeerNames(DependencyObject node)
    {
        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
        {
            if (VisualTreeHelper.GetChild(node, i) is not FrameworkElement child)
            {
                continue;
            }
            if (child is not TextBlock
                && !string.IsNullOrEmpty(AutomationProperties.GetAutomationId(child))
                && string.IsNullOrEmpty(AutomationProperties.GetName(child)))
            {
                AutomationProperties.SetName(child, UiStrings.GalleryPreviewA11yName);
            }
            ForceAnchoredPeerNames(child);
        }
    }

    /// <summary>当前表单 → 组件树根（空串属性不落 Props；容器类型带演示子件）。</summary>
    private ComponentDescriptor BuildDescriptor()
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in _values)
        {
            if (!string.IsNullOrEmpty(value))
            {
                props[key] = value;
            }
        }
        return new ComponentDescriptor
        {
            Type = _selectedType,
            Props = props,
            Children = DemoChildren(_selectedType),
        };
    }

    /// <summary>容器演示子件（row/column 两个、card 单内容）：预览与 JSON 同带，所改间距/内边距即刻可见。</summary>
    private static List<ComponentDescriptor> DemoChildren(string type)
    {
        if (type.Equals("card", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                new ComponentDescriptor
                {
                    Type = "text",
                    Props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["text"] = UiStrings.GallerySampleCardChild,
                    },
                },
            ];
        }
        var isContainer = type.Equals("row", StringComparison.OrdinalIgnoreCase)
            || type.Equals("column", StringComparison.OrdinalIgnoreCase);
        if (!isContainer)
        {
            return [];
        }
        return
        [
            new ComponentDescriptor
            {
                Type = "text",
                Props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["text"] = UiStrings.GallerySampleChild1,
                    ["tone"] = "ok",
                },
            },
            new ComponentDescriptor
            {
                Type = "statusdot",
                Props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["severity"] = "success",
                },
            },
        ];
    }

    /// <summary>通用模式预览用中性样例状态（定向模式直接传 _targetState，可空——见 RefreshPreviewAndJson）。</summary>
    private static WidgetState PreviewState() => new()
    {
        WidgetId = "preview",
        WidgetType = "preview",
        ConnectionId = "preview",
        Severity = Severity.Warning,
        Summary = "GLM · ¥110.00",
        Progress = 0.52,
    };

    private void OnApplyToSettings(object sender, RoutedEventArgs e)
    {
        if (IsTargeted)
        {
            if (_applyTargeted is null)
            {
                Feedback(UiStrings.GalleryFeedbackNotWiredTargeted, error: true);
                return;
            }
            // 参数覆盖随应用落盘（表单值即生成器覆盖键；Build 内部再钳 slider 到声明区间）
            var tree = TemplateOf(_templateId).Build(
                new Dictionary<string, string>(_paramValues, StringComparer.OrdinalIgnoreCase));
            var targetedMessage = _applyTargeted(tree, _applySurface);
            Feedback(targetedMessage, error: targetedMessage.StartsWith('✗'));
            RefreshInheritanceCaption(); // 应用成功即翻「此处已单独设置 · X」（继承态行与落盘态一致）
            return;
        }
        if (_applyToSettings is null)
        {
            Feedback(UiStrings.GalleryFeedbackNotWiredGeneric, error: true);
            return;
        }
        var message = _applyToSettings(BuildDescriptor());
        Feedback(message, error: message.StartsWith('✗'));
    }

    private void Feedback(string message, bool error = false)
    {
        _feedback.Text = message;
        _feedback.Foreground = error ? new SolidColorBrush(_palette.SeverityColor(Severity.Error)) : _muted;
    }
}
