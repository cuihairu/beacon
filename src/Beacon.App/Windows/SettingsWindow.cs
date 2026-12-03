using System.Globalization;
using System.Reflection;
using System.Threading;
using Beacon.App.Components;
using Beacon.App.Infrastructure;
using Beacon.App.Services;
using Beacon.Connections;
using Beacon.Core.Abstractions;
using Beacon.Core.Json;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Beacon.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Storage.Pickers;

namespace Beacon.App.Windows;

/// <summary>
/// Settings 窗口（B-801，RFC §38/§42，PowerToys 形态配置中心）：左侧模块目录（每模块独立 icon、
/// Provider 模块带启用开关——开启才见配置页），右侧对应页面：常规（热键/自启/语言/透明度/胶囊）、
/// 外观（主题卡片+配色色卡+级别色+动效，BEACON-THEME-002）、GitHub/智谱 GLM/自定义 HTTP（连接 CRUD + 组件向导，类型锁定模块）、
/// 高级（导入导出+通知规则）。启停经 ConnectionConfig.Enabled 落库，宿主跳过刷新、状态即时失效。
/// 凭据只进 DPAPI（严禁明文 JSON）；改动即存 config.json。
/// </summary>
internal sealed partial class SettingsWindow : Window
{
    /// <summary>配置中心模块行（PowerToys 形态）：Provider 模块 ConnectionType 非空 → 带启用开关。
    /// 显示名/副标题按当前语言取词（I18N-SETTINGS-1 批 3：nav.module.{key}.name/subtitle），语言切换时左栏整体重建。</summary>
    private sealed record ModuleDef(string Key, string Glyph, string? ConnectionType)
    {
        public string DisplayName => UiStrings.NavModuleName(Key);
        public string Subtitle => UiStrings.NavModuleSubtitle(Key);
    }

    private readonly BeaconRuntime _runtime;
    private readonly MotionEngine _motion;
    private SampleGalleryWindow? _gallery; // 组件中心单实例（关于区入口）
    private DesktopStageWindow? _stageWindow; // V2-STAGE-1：桌面实况单实例（5 视图）

    private string? _focusWidgetId; // V2-DESKTOP-1：从组件放置表「编辑样式」跳转时带入的组件焦点
    private TextBox _hotkeyBox = null!;
    private TextBlock? _hotkeyFeedback; // SET-UX-11：热键注册结果控件旁反馈（常规页构建时赋值）
    private ToggleSwitch _startupToggle = null!;
    private ToggleSwitch _lowPowerToggle = null!; // V2-GENERAL-1：省电时减少刷新（LowPowerReducePolling）
    private ComboBox _languageBox = null!;
    private ComboBox _pollBox = null!;
    private ComboBox _islandModeBox = null!; // 岛收起态展示方式档（ISLAND-D1 single|stack|carousel）：岛组内
    private ToggleSwitch _edgeCollapseToggle = null!; // 贴边收起（SET-UX-03 移入桌面显示页「窗口与看板」区）
    // 桌面显示页（SET-UX-01/02/03，2026-11-23 用户令原型落地批1）：状态条三档 + 窗口与看板区
    private Microsoft.UI.Xaml.Controls.RadioButton _statusBarOff = null!; // 关闭（只保留托盘入口）
    private Microsoft.UI.Xaml.Controls.RadioButton _statusBarCapsule = null!; // 右下角胶囊
    private Microsoft.UI.Xaml.Controls.RadioButton _statusBarIsland = null!; // 顶部悬浮岛
    private ComboBox _desktopLayoutBox = null!; // 桌面组件布局（panel|floating，重启生效；原「悬浮形态」档收编）
    private ToggleSwitch _numericFloatingToggle = null!; // 在桌面显示数值和额度（NumericFloatingEnabled 原字段）
    private ToggleSwitch _boardToggle = null!; // 允许打开看板（BoardEnabled 原字段）
    private Slider _desktopOpacitySlider = null!; // 窗口不透明度（UiOpacity 原字段，移入本页）
    private TextBlock _desktopOpacityValue = null!; // 不透明度百分比读数（NN% 实时随滑杆）

    private StackPanel _connectionList = null!;
    private ComboBox _connTypeBox = null!;
    private TextBox _connIdBox = null!;
    private Grid _settingsRoot = null!; // BEACON-THEME-001/002: root backplate re-brushed on live theme flips
    private string _lastPrefilledConnectionId = "";
    private TextBox _connEndpointBox = null!;
    private TextBox? _connUsageBox; // qwen 专属：自定义用量端点（官方额度口未开放，网关/代理口可填）
    private PasswordBox? _connConsoleBox; // mimo 专属：控制台登录 cookie（api-platform_ph，录了才显示套餐用量）
    private PasswordBox _connTokenBox = null!;
    private Button? _connGitHubLoginButton; // github 专属：Device Flow 登录向导（BEACON-OAUTH-001）
    private Button? _connGitHubReposButton; // github 专属：登录后选择关注仓库 CI（写组件向导 repo 下拉源）
    private Button? _connMimoLoginButton; // mimo 专属：浏览器登录录制控制台 Cookie（BEACON-OAUTH-001）
    private PasswordBox? _heraldFeedTokenBox; // herald 专属：私密 feed 令牌本体只写 DPAPI（herald:feed）
    private Expander? _connAdvancedExpander; // 高级配置折叠区（真实 ConnectionConfig.Settings 键，不再靠手改 JSON）
    private readonly Dictionary<string, FrameworkElement> _connAdvancedFields = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TextBox> _connAdvancedBoxes = new(StringComparer.OrdinalIgnoreCase);
    private ComboBox? _connAdvancedMethodBox;
    private ToggleSwitch? _connAdvancedAuthPrefixNoneBox;
    private CancellationTokenSource? _deviceFlowCts; // 进行中的 Device Flow 轮询（关窗/取消即停）

    // 自定义动作库编辑器（actions.json，高级页）：局域网打包机「触发打包」等用户自建动作
    private ComboBox? _actionTypeBox;
    private TextBox? _actionNameBox;
    private ToggleSwitch? _actionConfirmBox;
    private ComboBox? _actionScopeModeBox; // 作用范围三选一：all / type / connection
    private TextBox? _actionScopeTypeBox; // 指定组件类型（逗号分隔多值）
    private ComboBox? _actionScopeConnectionBox; // 指定连接（Tag=connection.Id）
    private TextBox? _actionUrlBox;
    private TextBox? _actionMethodBox;
    private TextBox? _actionBodyBox;
    private TextBox? _actionCommandBox;
    private TextBox? _actionArgsBox;
    private TextBox? _actionWorkDirBox;
    private TextBox? _actionWorkflowBox; // gh.workflow_dispatch：工作流（可由组件状态 payload 回落）
    private TextBox? _actionBranchBox;   // gh.workflow_dispatch：分支（缺省 main）
    private StackPanel? _actionList;
    private string? _actionListScope; // 动作列表作用域：null=自定义动作页全局库；向导步骤③=当前选中组件类型
    private TextBlock _actionFeedback = null!; // 与 _connFeedback 同风格：页面构建时赋值
    // WIZARD-3STEP-1：Provider 页三步向导（数据源 → 展示 → 动作）——步骤条节点刷色/刷 ItemStatus，
    // 步骤③面板随组件类型选择重建；状态随连接测试、组件增删、类型选择刷新
    private readonly List<Border> _providerStepBars = [];
    private readonly List<TextBlock> _providerStepLabels = [];
    private StackPanel? _actionStepPanel;
    private Button _connSaveButton = null!;
    private TextBlock _connFeedback = null!;
    private string? _editingConnectionId;

    private StackPanel _widgetList = null!;
    private ComboBox _widgetTypeBox = null!;
    private ComboBox _widgetConnectionBox = null!;
    private ComboBox _widgetTierBox = null!;
    private ComboBox _widgetIntervalBox = null!;
    private StackPanel _widgetFields = null!;
    private TextBox _widgetColorBox = null!;
    private ToggleSwitch _widgetPinBox = null!;
    private TextBlock _widgetFeedback = null!;
    private Button? _widgetSaveButton; // 新建/更新共用一个按钮，编辑态文案随 _editingWidgetId 切换
    private string? _editingWidgetId; // 组件字段编辑态：null=新建，非 null=复用原 Id 更新已有组件
    // 组件实例面（Phase 5 行 4）：组件树 JSON 编辑 + 尺寸档 + 桌面布局区——载入/校验/保存，清空=回传统渲染
    private WidgetConfig? _componentEditTarget;
    private TextBlock _componentEditHeader = null!;
    private TextBox _componentJsonBox = null!;
    private TextBlock _componentFeedback = null!;
    private ComboBox _sizeTierBox = null!;       // 尺寸档（TileSizing.SizeTierKey，三档沿 UiDensity 词汇）
    private ComboBox _layoutAnchorBox = null!;   // 桌面布局：锚点角
    private TextBox _layoutOffsetXBox = null!;   // 桌面布局：偏移 X（DIP）
    private TextBox _layoutOffsetYBox = null!;   // 桌面布局：偏移 Y（DIP）
    private ToggleSwitch _layoutCollapsedToggle = null!; // 桌面布局：吸边收起
    private ComboBox _layoutMonitorBox = null!;  // 桌面布局：显示器
    private bool _instanceLoading;               // 实例面载入回填守卫（SelectionChanged 不触发保存链）
    // 可视化树编辑器（Phase 5 行 4 第三片）：TreeView 结构化编辑——树操作回写 JSON 框，
    // 保存仍走 SaveComponentTree 单一校验落盘链（ComponentTreeValidator 前置 + UpsertWidget 二次防呆）
    private TreeView _componentTree = null!;
    private ComboBox _nodeTypeBox = null!;
    private TextBox _nodeIdBox = null!;
    private TextBox _nodePropsBox = null!;
    private TextBlock _nodeFeedback = null!;
    private Dictionary<string, ComponentDescriptor> _editSurfaces = []; // 树编辑工作副本（JSON 框是落盘真源）

    private readonly Dictionary<string, TextBox> _colorBoxes = [];
    private TextBlock _appearanceFeedback = null!;
    private ComboBox _motionModeBox = null!;
    private Slider _motionIntensitySlider = null!;
    private ComboBox _progressStyleBox = null!;
    private ComboBox _densityBox = null!;
    private Border _previewHost = null!;
    private Ellipse _previewLight = null!;
    private TextBlock _importFeedback = null!;

    /// <summary>常规设置落库后触发（App 侧重注册热键/自启/胶囊显隐/透明度）。</summary>
    public event Action? SettingsApplied;

    /// <summary>Pin/Unpin 或组件增删落库后触发（App 侧重建 L0 tile 集）。</summary>
    public event Action? PinsChanged;

    public SettingsWindow(BeaconRuntime runtime)
    {
        _runtime = runtime;
        _motion = new MotionEngine(runtime.Config); // 预览与运行时同引擎：设置改档即刻反映到预览
        Title = UiStrings.SettingsWindowTitle;
        Content = BuildRoot();
        // 两栏目录形态需要比默认更宽：WinUI Window 没有 Width/Height，走 AppWindow（物理像素 × DPI）。
        // 2026-10-10 用户令「窗口本身可调整大小并记住尺寸」：config 记忆上次的窗口 DIP 尺寸，
        // 0/非法值落默认 880×640；新值由 root.SizeChanged + 800ms 防抖落盘（ScheduleWindowSizeSave）
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var dpi = Infrastructure.NativeMethods.GetDpiForWindow(hwnd) / 96.0;
        var width = _runtime.Config.App.SettingsWindowWidth is double w && w >= 600 ? w : 880;
        var height = _runtime.Config.App.SettingsWindowHeight is double h && h >= 400 ? h : 640;
        // 记忆尺寸记的是 Bounds（客户区 DIP，SaveWindowSizeNow），AppWindow.Resize 设的是外框——
        // 两者差一条标题栏+边框，直接喂客户区需求会让每次开窗都比记忆尺寸矮一截、底部内容裁在
        // 可调边距底下（2026-10-14 缺陷单同型，与 tile 进度条裁切同根因）。按 ChromeSizePx 补回差值。
        var (chromeWidth, chromeHeight) = Infrastructure.NativeMethods.ChromeSizePx(hwnd);
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32
        {
            Width = DpiLayoutMath.ToPx(width, dpi) + chromeWidth,
            Height = DpiLayoutMath.ToPx(height, dpi) + chromeHeight,
        });
        Services.AppIcon.Apply(AppWindow, _runtime.Logger); // 任务栏/Alt-Tab 图标（unpackaged 不会自动用 exe 图标）
        // BEACON-THEME-001: seed root override from config (Application value is the same config
        // resolved at App ctor, so this is consistent); subscribe for live flips. This window is
        // created per open, so the subscription must die with it (Closed unsubscribes).
        ThemeColors.ApplyRootTheme((FrameworkElement)Content, _runtime.Config.App.Theme);
        ThemeRuntime.Changed += OnThemeChanged;
        UiStrings.LanguageChanged += OnLanguageChanged; // I18N-SETTINGS-1 批 3：语言切换即时重画导航壳（同 OnThemeChanged 口径，随窗关闭退订）
        Closed += (_, _) =>
        {
            ThemeRuntime.Changed -= OnThemeChanged;
            UiStrings.LanguageChanged -= OnLanguageChanged;
        };
    }

    /// <summary>I18N-SETTINGS-1 批 3：语言切换即时重画——窗口标题 + 左栏行（模块名/副标题/分组头/计数头/读屏名
    /// 全经 UiStrings 取词）+ 右栏当前页（复用 OnThemeChanged 的根背板刷 + 当前页重建）。延一拍派发：切语言的
    /// SelectionChanged 仍在栈上时同步重建会拆掉发事件的 ComboBox 本身（旧实例弹层收合/模式查询撞上已离树 peer）。</summary>
    private void OnLanguageChanged()
    {
        DispatcherQueue.TryEnqueue(() => DispatcherQueueGuard.RunGuarded(() =>
        {
            Title = UiStrings.SettingsWindowTitle;
            RebuildModuleRows();
            OnThemeChanged();
        }));
    }

    /// <summary>BEACON-THEME-001: live theme flip repaint — SelectModule rebuilds the right pane
    /// with fresh ThemeColors brushes (title/text rows carry static brushes). _selectedKey is always
    /// set (ctor selects the first module); fall back to it if the key lookup misses. The root
    /// background is also re-brushed: the window has no SystemBackdrop, so without it the WinUI
    /// startup-baseline (dark) window base keeps showing through and light-theme primary text
    /// (dark ink) becomes unreadable black-on-black (imac 2026-11-28 light flip evidence).</summary>
    private void OnThemeChanged()
    {
        _settingsRoot.Background = new SolidColorBrush(ThemeColors.Surface());
        var current = _modules.FirstOrDefault(m => m.Key == _selectedKey) ?? _modules[0];
        SelectModule(current);
    }

    private UIElement BuildRoot()
    {
        _modules =
        [
            // 显示名/副标题走 UiStrings nav.module.{key}.*（I18N-SETTINGS-1 批 3），此处只留键/字形/连接类型。
            // V2-NAV-1（2026-12-02 用户令 v2 原型落地）：侧栏收敛为 8 项（常规/桌面显示/外观/数据来源/
            // 组件/动作/组件样式/备份与诊断），17 个 Provider 不再各占一行——收编进「数据来源」页服务卡
            // 网格（SettingsWindow.Sources.cs），类型跳转（OpenModule(type)）经 OpenSourcesService 兼容。
            new ModuleDef("general", "\ue713", null),
            new ModuleDef("desktop", "\ue7f4", null), // TVMonitor 字形（SET-UX-02/03 桌面显示统一入口）
            new ModuleDef("appearance", "\ue790", null),
            new ModuleDef("sources", "\ue774", null), // V2-SOURCES-1：数据来源统一入口（含全部 Provider）
            new ModuleDef("components", "\ue71d", null),
            new ModuleDef("actions", "\ue945", null), // UI/UX 审计：原与诊断/导入导出/通知规则堆一页，动作编辑器占首屏把后半压到视口外
            new ModuleDef("style", "\uE8D3", null), // V2-STYLE-1：组件样式（Color 字形）
            new ModuleDef("advanced", "\ue90f", null),
        ];

        // 2026-10-10 修：模块列表包 ScrollViewer（16 项在 640 高窗口必溢出，此前直接被裁掉看不见）
        _leftPanel = new StackPanel { Spacing = 2 };
        var leftHost = new ScrollViewer
        {
            // 常驻 Visible：底部还有模块这件事必须一眼可见，禁止靠拖窗口发现
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 10, 0),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(leftHost, "settings-left-host"); // UIA 取证/自动化入口
        leftHost.Content = _leftPanel;

        // 2026-10-10 用户令「设置搜索框」：输入过滤模块+字段（DisplayName/Subtitle），回车跳第一个命中。
        // 过滤改行 Visibility（不重建），计数标题同步「N/M」；左栏纵向堆叠 = 搜索框(自适高) + 列表(撑满)
        _searchBox = new TextBox
        {
            PlaceholderText = UiStrings.NavSearchPlaceholder,
            FontSize = DesignTokens.FontBody,
            Margin = new Thickness(0, 0, 0, 8),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_searchBox, "settings-search");
        // 可访问性（Phase 5 行 5）：占位文本输入后消失且不作 Name，屏幕阅读器只念「编辑」——补显式 Name
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_searchBox, UiStrings.NavSearchName);
        _searchBox.TextChanged += (_, _) => ApplyModuleFilter();
        _searchBox.KeyDown += (sender, e) =>
        {
            if (e.Key is not global::Windows.System.VirtualKey.Enter)
            {
                return;
            }
            ApplyModuleFilter(); // 兜底重算命中：ValuePattern.SetValue 偶发不触发 TextChange 时不至于空跳
            // SET-UX-08：字段命中优先——进页后展开分组、滚动并聚焦到控件本体；无字段命中退模块跳转（旧口径）
            if (_firstFieldHit is { } fieldHit)
            {
                JumpToSetting(fieldHit);
            }
            else if (_firstFilterHit is { } hit)
            {
                SelectModule(hit);
            }
            if (sender is TextBox box)
            {
                box.Focus(Microsoft.UI.Xaml.FocusState.Keyboard); // 焦点先回搜索框；延一拍的 FocusAnchor 再挪到目标控件
            }
        };
        var leftColumn = new Grid();
        leftColumn.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) });
        leftColumn.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_searchBox, 0);
        Grid.SetRow(leftHost, 1);
        leftColumn.Children.Add(_searchBox);
        leftColumn.Children.Add(leftHost);

        _rightHost = new ScrollViewer
        {
            // 左内边距 16：右栏内容不贴分隔条黑线（2026-10-10 用户令「常规不要贴着黑线，保持一点距离」）；
            // 与左栏 ScrollViewer 右侧 10 的滚动条留白对称，两栏各自离中线有呼吸位。
            // V2-FIX 2026-12-02：右侧补 16——此前右边距为 0，卡片网格（样式卡 3 列）撑满时贴住滚动条
            // 被裁切，用户截图反馈「右边没有边距」。顶/底也补 8 让首末行不粘窗口边。
            Padding = new Thickness(16, 8, 16, 8),
            // UI/UX 审计：Auto 档在内容略溢出时只出细滚动条，底部还有内容这件事无提示——常驻 Visible
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        // 2026-10-10 用户令三段式：左导航(可拖宽) | GridSplitter | 右内容。列宽钳位 [200, 420]
        // （用户规格「固定起始 200」/右 min 420），初值读 config.SettingsSidebarWidth（拖动落盘、启动恢复）
        _leftColumn = new ColumnDefinition
        {
            Width = new GridLength(Math.Clamp(
                _runtime.Config.App.SettingsSidebarWidth is double saved && saved > 0 ? saved : 264,
                LeftColumnMin, LeftColumnMax)),
        };
        var splitter = BuildColumnSplitter();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(_leftColumn);
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(leftColumn, 0);
        Grid.SetColumn(splitter, 1);
        Grid.SetColumn(_rightHost, 2);
        grid.Children.Add(leftColumn);
        grid.Children.Add(splitter);
        grid.Children.Add(_rightHost);

        RebuildModuleRows();
        SelectModule(_modules[0]);

        // Explicit Surface backplate (not the default window base): the window has no
        // SystemBackdrop, so the WinUI startup baseline (dark) would keep showing through a
        // light-theme flip and leave dark text on a black field. Re-brushed on theme flips
        // (OnThemeChanged) since ThemeColors brushes are static snapshots.
        var root = new Grid
        {
            Padding = new Thickness(16, 14, 16, 14),
            Background = new SolidColorBrush(ThemeColors.Surface()),
            Children = { grid },
        };
        _settingsRoot = root;
        root.SizeChanged += (_, _) => ScheduleWindowSizeSave(); // 拖窗/初始布局都进防抖，800ms 静止才落盘
        return root;
    }
    private static TextBlock Hint(string text) => new()
    {
        Text = text,
        FontSize = DesignTokens.FontBody,
        Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
        TextWrapping = TextWrapping.Wrap,
    };

    // —— SOURCES-UX 共用视觉原语：各页统一语言，避免脏灰/定宽/深浅主题不一致 ——

    /// <summary>控件下方的字段说明（短 Header 配套）：脚注字号 + 三级文字 + 紧凑上边距。</summary>
    private static TextBlock FieldHint(string text) => new()
    {
        Text = text,
        FontSize = DesignTokens.FontFootnote,
        Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, -4, 0, 0),
    };

    /// <summary>表单/编辑器外层卡片：替换旧的固定近黑半透明灰（深浅主题都发脏），改主题感知卡片底 + 1px 描边。</summary>
    private static Border Card(UIElement child, double padding = 10) => new()
    {
        Padding = new Thickness(padding),
        CornerRadius = DesignTokens.RadiusCard,
        Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
        BorderThickness = new Thickness(1),
        BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
        Child = child,
    };

    /// <summary>选择卡底色：选中=低透明品牌色；未选中=卡片底（原型 CSS .choice{background:var(--card)}），
    /// 不用 Transparent——后者在深色/浅色主题下都露出父容器底色，卡片失去可辨边界。</summary>
    private static Brush SelectedCardBackground(bool selected)
        => new SolidColorBrush(selected ? ThemeColors.BrandHalo() : ThemeColors.SurfaceCard());

    private static StackPanel PageShell() => new() { Spacing = 14, Padding = new Thickness(4, 2, 4, 16) };
    private static void SetVisible(FrameworkElement? element, bool visible)
    {
        if (element is { } box)
        {
            box.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }
    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = DesignTokens.FontHeader,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Margin = new Thickness(0, 8, 0, 0),
    };

    private static void Feedback(TextBlock target, string message, bool error)
    {
        target.Text = message;
        target.Foreground = new SolidColorBrush(error
            ? SeverityPalette.Rgb(255, 248, 81, 73)
            : SeverityPalette.Rgb(255, 139, 148, 158));
    }

    // —— V2 视觉原语：把 prototype-v2.html 的 page-head / section-head / card row / choice / chip /
    //    panel / table / stepbar 收敛成同一套 WinUI 构件。各页只负责填真实内容，不再各写一套堆叠表单。 ——

    private const double V2PageTitleSize = 20;

    private enum V2ChipTone
    {
        Neutral,
        Good,
        Warn,
        Bad,
        Info,
    }

    /// <summary>页头：标题 + 副文案在左，页面级动作在右（原型 .page-head）。</summary>
    private static UIElement V2PageHead(string title, string subtitle, FrameworkElement? action = null)
    {
        var head = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 4) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = V2PageTitleSize,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        };
        // P2-5：窄窗标题几何断言锚（BoundingRectangle 不越窗框=未截断）。
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(titleBlock, "page-head-title");
        text.Children.Add(titleBlock);
        text.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        Grid.SetColumn(text, 0);
        head.Children.Add(text);
        if (action is not null)
        {
            action.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(action, 1);
            head.Children.Add(action);
        }
        return head;
    }

    /// <summary>分区头：左侧标题、右侧说明（原型 .section-head）。</summary>
    private static UIElement V2SectionHead(string title, string? note = null)
    {
        var head = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 10, 0, 8) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = DesignTokens.FontHeader,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (!string.IsNullOrWhiteSpace(note))
        {
            var noteText = new TextBlock
            {
                Text = note,
                FontSize = DesignTokens.FontBody,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                TextAlignment = TextAlignment.Right,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(noteText, 1);
            head.Children.Add(noteText);
        }
        return head;
    }

    /// <summary>原型 .card：主题感知卡片底 + 1px 描边，行之间一条发丝分隔线。</summary>
    private static Border V2Card(params FrameworkElement[] rows)
    {
        var panel = new StackPanel();
        for (var i = 0; i < rows.Length; i++)
        {
            if (i > 0)
            {
                panel.Children.Add(new Border
                {
                    Height = 1,
                    Background = new SolidColorBrush(ThemeColors.TextTertiary()),
                    Opacity = 0.35,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                });
            }
            panel.Children.Add(rows[i]);
        }
        return new Border
        {
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
            CornerRadius = DesignTokens.RadiusCard,
            Child = panel,
        };
    }

    /// <summary>原型 .row：左标题+描述，右控件。控件自带 Header 时清掉，避免双重标签。</summary>
    private static FrameworkElement V2Row(string title, string desc, FrameworkElement control, FrameworkElement? footnote = null, string? semanticId = null)
    {
        ClearControlHeader(control);
        control.HorizontalAlignment = HorizontalAlignment.Right;
        control.VerticalAlignment = VerticalAlignment.Center;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control, title);

        var left = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        var descBlock = new TextBlock
        {
            Text = desc,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        };
        // P0-2：语义锚与可见文案解耦——CI 按语义键读锚存在性，文案改版不牵连断言。
        if (semanticId is not null)
        {
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(descBlock, semanticId);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(descBlock, semanticId);
        }
        left.Children.Add(descBlock);
        if (footnote is not null)
        {
            left.Children.Add(footnote);
        }

        var row = new Grid { ColumnSpacing = 18, Padding = new Thickness(14, 10, 14, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 0 });
        Grid.SetColumn(left, 0);
        row.Children.Add(left);
        Grid.SetColumn(control, 1);
        row.Children.Add(control);
        return row;
    }

    /// <summary>清掉 WinUI 控件自带 Header（各控件未共享一个带 Header 的基类，走属性反射）。</summary>
    private static void ClearControlHeader(FrameworkElement control)
    {
        var header = control.GetType().GetProperty("Header");
        if (header is { CanWrite: true })
        {
            header.SetValue(control, null);
        }
    }

    /// <summary>原型 .chip / .chip.good|warn|bad|blue。</summary>
    private static Border V2Chip(string text, V2ChipTone tone = V2ChipTone.Neutral)
    {
        var color = tone switch
        {
            V2ChipTone.Good => ThemeColors.StatusOk(),
            V2ChipTone.Warn => ThemeColors.StatusWarn(),
            V2ChipTone.Bad => ThemeColors.StatusCrit(),
            V2ChipTone.Info => ThemeColors.AccentFill(),
            _ => ThemeColors.TextSecondary(),
        };
        return new Border
        {
            Background = new SolidColorBrush(ThemeColors.Halo(color, tone == V2ChipTone.Neutral ? (byte)28 : (byte)42)),
            BorderBrush = new SolidColorBrush(ThemeColors.Halo(color, 100)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(8, 2, 8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(tone == V2ChipTone.Neutral ? ThemeColors.TextSecondary() : color),
                TextWrapping = TextWrapping.NoWrap,
            },
        };
    }

    /// <summary>原型 .choice：上方示意图 + 粗体标题 + 小字说明；选中态品牌描边+淡底。</summary>
    private static Button V2Choice(string automationId, string title, string desc, UIElement preview, bool selected, RoutedEventHandler onClick)
    {
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new Border
        {
            Height = 56,
            CornerRadius = DesignTokens.RadiusInner,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8),
            Child = preview,
        });
        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        var card = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Padding = new Thickness(10),
            CornerRadius = DesignTokens.RadiusCard,
            BorderThickness = new Thickness(1), // 选中态换底色+品牌描边，不换边框宽度（内容不位移）
            BorderBrush = new SolidColorBrush(selected ? ThemeColors.Brand() : ThemeColors.TextTertiary()),
            Background = SelectedCardBackground(selected),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(card, automationId);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, title);
        card.Click += onClick;
        return card;
    }

    /// <summary>原型 .panel：独立内容面板（详情/连接设置/刷新频率等）。</summary>
    private static Border V2Panel(string title, string? desc, UIElement content)
    {
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = DesignTokens.FontSubtitle,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        if (!string.IsNullOrWhiteSpace(desc))
        {
            body.Children.Add(new TextBlock
            {
                Text = desc,
                FontSize = DesignTokens.FontCaption + 1,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        body.Children.Add(content);
        return new Border
        {
            Padding = new Thickness(14),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
            Child = body,
        };
    }

    /// <summary>原型 .stepbar：三步流程，已完成=绿，当前=品牌色，未开始=灰。</summary>
    private static UIElement V2StepBar(params (string Label, string State)[] steps)
    {
        var grid = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        for (var i = 0; i < steps.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
            var color = steps[i].State switch
            {
                "done" => ThemeColors.StatusOk(),
                "current" => ThemeColors.Brand(),
                _ => ThemeColors.TextTertiary(),
            };
            var cell = new StackPanel { Spacing = 4 };
            cell.Children.Add(new Border { Height = 2, Background = new SolidColorBrush(color), HorizontalAlignment = HorizontalAlignment.Stretch });
            cell.Children.Add(new TextBlock
            {
                Text = steps[i].Label,
                FontSize = DesignTokens.FontCaption + 1,
                Foreground = new SolidColorBrush(steps[i].State == "" ? ThemeColors.TextTertiary() : color),
                TextWrapping = TextWrapping.Wrap,
            });
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }
        return grid;
    }

    /// <summary>原型表格：表头 + 发丝分隔行；列宽由调用方按原型列语义给定。</summary>
    private static Border V2Table(GridLength[] columns, string[] headers, IReadOnlyList<FrameworkElement[]> rows)
    {
        var panel = new StackPanel();

        FrameworkElement BuildRow(FrameworkElement[] cells, bool header)
        {
            var grid = new Grid { ColumnSpacing = 8, Padding = new Thickness(12, header ? 8 : 10, 12, header ? 8 : 10) };
            foreach (var column in columns)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = column, MinWidth = 0 });
            }
            for (var i = 0; i < cells.Length && i < columns.Length; i++)
            {
                Grid.SetColumn(cells[i], i);
                grid.Children.Add(cells[i]);
            }
            if (header)
            {
                grid.Background = new SolidColorBrush(ThemeColors.Halo(ThemeColors.TextSecondary(), 20));
            }
            return grid;
        }

        var headerCells = headers.Select(text => (FrameworkElement)new TextBlock
        {
            Text = text,
            FontSize = DesignTokens.FontCaption + 1,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        }).ToArray();
        panel.Children.Add(BuildRow(headerCells, header: true));
        foreach (var row in rows)
        {
            panel.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(ThemeColors.TextTertiary()), Opacity = 0.3 });
            panel.Children.Add(BuildRow(row, header: false));
        }
        return new Border
        {
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
            CornerRadius = DesignTokens.RadiusCard,
            Child = panel,
        };
    }

    /// <summary>原型 .between：左右两端对齐的一行（详情/刷新/面板头部）。</summary>
    private static FrameworkElement V2Between(FrameworkElement left, FrameworkElement? right = null)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);
        if (right is not null)
        {
            right.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
        }
        return grid;
    }

    private static int IndexOfTag(ComboBox box, string? tag)
    {
        for (var index = 0; index < box.Items.Count; index++)
        {
            if (box.Items[index] is ComboBoxItem { Tag: { } itemTag } && string.Equals(itemTag.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }
        return -1;
    }

    /// <summary>ComboBox 选中项 Tag（可为 null：页面未构建/无选中时调用方以 ?? 兜底——CS8604 防运行时 NRE）。</summary>
    private static string? TagOf(ComboBox? box)
        => box?.SelectedItem is ComboBoxItem { Tag: { } tag } ? tag.ToString() : null;
}
