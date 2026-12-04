using System.Text;
using Beacon.App.Infrastructure;
using Beacon.App.Services;
using Beacon.Core.Abstractions;
using Beacon.Core.Events;
using Beacon.Core.Models;
using Beacon.Core.Selectors;
using Beacon.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Beacon.App;

/// <summary>应用入口：单实例、托盘常驻、无主窗口启动（RFC §39 Startup）。</summary>
public partial class App : Application
{
    public static App Instance { get; private set; } = null!;

    public IServiceProvider Services { get; private set; } = null!;

    public DispatcherQueue Dispatcher { get; private set; } = null!;

    private ILogger<App> _logger = null!;
    private Windows.QuickPanelWindow? _quickPanel;
    private Windows.CapsuleWindow? _capsule;
    private Windows.PinnedHostWindow? _pinnedHost;
    private Windows.FloatingTileHost? _floatingHost;
    private TopmostGuard? _topmostGuard;
    private IntPtr _suspendResumeRegistration; // 睡眠唤醒通知句柄（master-plan §9；ShutdownApp 反注册）
    private int _activePollInterval; // 当前调度在用的全局检查频率（设置改动检测，变化才重建调度）
    private BeaconRuntime? _runtime; // 运行时单例（Config 即 JsonConfigurationStore——看板载体开关读实时配置）
    private readonly Dictionary<string, Windows.DetailWindow> _detailWindows = [];
    private readonly Dictionary<string, WidgetState> _lastStates = []; // 悬停预览/岛计划共用留底（UI 线程内改字典，无锁）
    private int _islandUnread; // 岛徽标未读（NotificationRaised 采样，未读优先、异常次之）
    private int _islandAbnormal; // 岛徽标异常计数（warn+err，AggregateStatusChanged 采样）
    private double _islandOkShare = 1.0; // 岛环/条健康份额（ok 占比，UpdateStatus 同口径缓存）
    // BEACON-ISLAND-AA-1 B2：聚合计数字面为零=无数据（启动首帧即无数据；首拍 AggregateStatusChanged
    // 按 IslandAggregateFacts.NoData 刷新）——计划侧据此画空轨道、环心不落读数。
    private bool _islandNoData = true;
    private Severity _islandOverall = Severity.Success; // 岛总体级别（聚合链实时）
    private int _islandCarouselTick; // 轮播轮转下标（每 4s +1，计划 i mod n 回卷）
    private Microsoft.UI.Xaml.DispatcherTimer? _islandCarouselTimer; // 轮播节拍（仅 carousel 档且池>1 激活）

    public App()
    {
        Instance = this;
        // 控制台日志走 UTF-8：Windows 默认 OEM/GBK 代码页会让终端把中文日志显示成乱码。
        // GUI 启动无控制台时可能抛 IOException，静默忽略即可（文件日志本来就是 UTF-8）。
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
            // no console attached
        }
        // B-105 崩溃兜底必须在一切之前挂上：托盘常驻无主窗，异常被吞=用户眼里「点了没反应」。
        // 这三个处理器原先在 OnLaunched 中段才注册，此前（构造器读配置等）的异常零痕迹静默死亡。
        UnhandledException += (_, e) =>
        {
            _logger?.LogError(e.Exception, "XAML unhandled exception: {Message}", e.Message);
            CrashLog.Write("XAML 未处理异常：" + e.Message, e.Exception);
            e.Handled = true; // 常驻应用不闪退（RFC §10 崩溃兜底）
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            _logger?.LogCritical(e.ExceptionObject as Exception, "Fatal (terminating={IsTerminating})", e.IsTerminating);
            CrashLog.Write($"进程级未处理异常（terminating={e.IsTerminating}）", e.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            _logger?.LogError(e.Exception, "Unobserved task exception");
            CrashLog.Write("未观察 Task 异常（已观察，不影响进程）", e.Exception);
            e.SetObserved();
        };
        InitializeComponent();
        string? theme = null;
        try
        {
            // B-801 外观主题：Application.RequestedTheme 只能在构造器设——作为启动基线保留；
            // 活窗即时切换（BEACON-THEME-001）走每窗 FrameworkElement.RequestedTheme + ThemeRuntime。
            theme = new Storage.AppConfigFile().Load().Theme?.Trim().ToLowerInvariant();
            if (theme == "light")
            {
                RequestedTheme = ApplicationTheme.Light;
            }
            else if (theme == "dark")
            {
                RequestedTheme = ApplicationTheme.Dark;
            }
        }
        catch
        {
            // 主题读不出来（配置损坏等）就跟随系统，不因外观配置阻断启动
        }
        // BEACON-THEME-001: seed the live IsDark source (ThemeColors reads it; settings save flips
        // it). Outside the try: with config unreadable, null still resolves as follow-system.
        ThemeRuntime.Initialize(theme, RequestedTheme == ApplicationTheme.Dark);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Startup();
        }
        catch (Exception exception)
        {
            // 启动失败必须可见：弹窗给出异常与日志路径（XAML 兜底 Handled=true 只保进程，
            // 用户侧仍是「没反应」——所以 OnLaunched 单独兜，亮明错误再退）。
            _logger?.LogCritical(exception, "Beacon 启动失败");
            CrashLog.Alert("Beacon 启动失败", exception);
            Exit();
        }
    }

    /// <summary>
    /// debug 崩溃注入（todo 行 71，环境变量门控，缺省零行为）：<c>BEACON_DEBUG_CRASH=&lt;秒&gt;</c> 时
    /// 延迟在 UI 线程抛未处理异常——经 <see cref="Beacon.App.Services.DispatcherQueueGuard"/> 兜底落日志（含堆栈），
    /// 进程存活、悬浮窗不丢（行 24「人为抛异常」半的注入面）。历史：最初裸 TryEnqueue 派发并预期走
    /// XAML UnhandledException，nightly 38459944253 场景 V3 证实 WinUI 3 无此路由（无
    /// DispatcherQueue.HandlerException 事件，进程直接退出）——该发现催生了 DispatcherQueueGuard。
    /// 与 Core 侧 BEACON_DEBUG_SEVERITY（状态注入）同族，只进 CI 场景与装机演练，不进设置 UI。
    /// </summary>
    private void ScheduleDebugCrashInjection()
    {
        var raw = Environment.GetEnvironmentVariable("BEACON_DEBUG_CRASH");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }
        if (!double.TryParse(raw, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var seconds) || seconds <= 0)
        {
            return; // 非法值静默跳过：注入面不得反噬正常启动
        }
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds)).ConfigureAwait(false);
            // Dispatcher 回 UI 线程抛：EnqueueGuarded 兜底落日志保进程（原裸 TryEnqueue 派发在
            // WinUI 3 无任何异常路由——38459944253 V3 红即此发现，详见 DispatcherQueueGuard 头注）。
            Dispatcher.EnqueueGuarded(() => throw new InvalidOperationException(
                $"Beacon debug crash injection (BEACON_DEBUG_CRASH={raw}s) — expect the dispatcher guard to log and keep the process alive."));
        });
    }

    private void Startup()
    {
        Dispatcher = DispatcherQueue.GetForCurrentThread();
        // V2-GENERAL-1 省电档：Core 平台无关，电池状态在此注入（WinRT PowerManager；
        // 无电池台式机 BatteryStatus=NotPresent → false，零行为变更）。设置改动重建调度时重读。
        LowPowerState.IsBatteryPowered = static () =>
            global::Windows.System.Power.PowerManager.BatteryStatus != global::Windows.System.Power.BatteryStatus.NotPresent;
        Services = BuildServices();
        _logger = Services.GetRequiredService<ILogger<App>>();
        DispatcherQueueGuard.SetLogger(_logger); // 派发兜底日志面（此前 CrashLog 独立兜底）

        // B-501：Toast 基础设施——激活路由要在任何窗口创建前注册（支持 Toast 冷启动回放）
        var toast = Services.GetRequiredService<ToastNotificationService>();
        toast.Initialize();
        toast.Activated += activation => Dispatcher.EnqueueGuarded(() => OpenToastTarget(activation));

        var guard = Services.GetRequiredService<SingleInstanceGuard>();
        if (!guard.IsPrimary)
        {
            // B-101 验收：二次启动不重复进程，并唤出既有实例
            guard.SignalExisting();
            _logger.LogInformation("Secondary instance exit.");
            Exit();
            return;
        }

        guard.OnActivate(() => Dispatcher.EnqueueGuarded(() =>
            Services.GetRequiredService<TrayIconService>().ShowBalloon("Beacon", UiStrings.AppBalloonAlreadyRunning)));

        // B-504/B-602：运行时先行装配，L2 Quick Panel 直接消费事件流（缓存优先，打开零等待）
        var runtime = BeaconRuntime.Start(toast, _logger);
        _runtime = runtime; // 退出/载体开关等实例方法读实时配置（Config 即 JsonConfigurationStore）
        // 配置读取诊断（用户令：读取失败不静默清——恢复尝试 + 提示）：损坏原件已留档 *.corrupt，
        // .bak 可恢复时已生效；逐条落错误日志，托盘气泡在 tray.Initialize() 之后统一发（气泡服务未
        // 初始化时发了也白发，且 tray 变量此刻还没声明——CI CS0841 实证）
        foreach (var loadError in runtime.Config.LoadErrors)
        {
            _logger.LogError("配置读取失败：{LoadError}", loadError);
        }
        var dispatcher = Services.GetRequiredService<IUiDispatcher>();
        var tray = Services.GetRequiredService<TrayIconService>();
        // 界面语言先行（2026-10-14 用户单②）：任何窗口/菜单创建前定语言口径，看板首屏不吃 XAML 英文缺省
        UiStrings.SetLanguage(runtime.Config.App.Language);
        tray.Palette = new UiPalette(runtime.Config); // B-706：托盘圆点按 appearance.SeverityColors 运行时绘制
        // 组件中心隐藏集注入聚合源头（ISLAND-RING-1 扩围①）：勾掉的组件不进任何聚合消费面
        runtime.Aggregator.SetHiddenComponentsProvider(() => runtime.Config.App.HiddenComponents);
        _quickPanel = new Windows.QuickPanelWindow(runtime, dispatcher, Services.GetRequiredService<ShellStateStore>()); // PANEL-UPGRADE-1：看板尺寸/位置记忆走 shell-state
        var quickPanel = _quickPanel;
        tray.OpenPanelRequested += () => ToggleBoard(); // 看板载体开关：关=不可唤起、已开即收（ISLAND-RING-1 扩围②）
        // 面板常驻（2026-10-11 用户令「右键菜单前打勾，显示消息的面板就可以一直在」）：
        // 勾选态实时读 config（菜单每次打开重绘）；点击落盘 + 打勾即刻显示（已显示不动，不翻转）
        tray.IsKeepPanelOn = () => runtime.Config.App.KeepQuickPanelOpen;
        tray.KeepPanelToggled += () =>
        {
            runtime.Config.App.KeepQuickPanelOpen = !runtime.Config.App.KeepQuickPanelOpen;
            runtime.Config.SaveApp();
            if (runtime.Config.App.KeepQuickPanelOpen)
            {
                Dispatcher.EnqueueGuarded(quickPanel.Show);
            }
        };
        quickPanel.DetailRequested += state => OpenDetail(runtime, state); // B-603：L2 单击进 L3
        // 注：此处理器声明早于 capsule 局部变量（CS0841），不触岛刷新——组件中心显隐走
        // settingsWindow.PinsChanged（声明在后，带 Republish+RefreshComponents）
        quickPanel.PinsChanged += () => Dispatcher.EnqueueGuarded(() => { _pinnedHost?.ReloadTiles(); _floatingHost?.ReloadTiles(); runtime.Aggregator.Republish(); }); // B-702：Pin 入口联动 L0
        // B-503 语义分化（2026-10-14 用户单④）：Notifications 入口 = 打开面板并聚焦通知中心视图
        // （原实现与 Open Beacon 同为 Toggle——两个同义入口正是用户困惑点；设计意图见 mvp-issues B-503
        // 「托盘菜单含常用 Action 与 Notifications 入口」+ App.xaml.cs 原注释「→ L2 通知中心视图」）
        tray.NotificationsRequested += () => Dispatcher.EnqueueGuarded(quickPanel.OpenNotifications);
        tray.ExitRequested += () => Dispatcher.EnqueueGuarded(ShutdownApp);
        tray.Initialize();
        // 托盘常驻无主窗口：启动即给可见反馈，避免被当成「点了没反应」
        tray.ShowBalloon("Beacon", UiStrings.AppBalloonStarted);
        // 配置读取失败的一次性托盘警示放最后发（覆盖启动气泡，警示是用户更需要看到的）
        if (runtime.Config.LoadErrors.Count > 0)
        {
            tray.ShowBalloon("Beacon",
                UiStrings.AppBalloonConfigFailed(runtime.Config.LoadErrors.Count),
                Infrastructure.NativeMethods.NIIF_WARNING);
        }

        // B-504：胶囊/托盘接真实聚合。胶囊窗懒实例化（回归 41958504066/41963265872 修复）：
        // 此前无条件 new + Activate——showCapsule=false（CI 各场景缺省口径）也常驻一个置顶工具窗，
        // UIA 自动化被置顶窗干扰。现改为仅 ShowCapsule=true 才建窗（EnsureCapsule）；设置页开关
        // 运行时切换即建/关（ApplySettingsEffects），开关即时生效语义保持。悬浮岛（CapsuleIsland）
        // 是胶囊窗的形态开关，不单独建窗——窗存不存在只由 ShowCapsule 决定。
        Windows.CapsuleWindow? capsule = null;
        // settingsWindow / hotkey 声明前置：EnsureCapsule（经 OpenSettings → ApplySettingsEffects
        // 闭包链）在下方启动段就被调用，C# 定赋值分析穿透局部函数引用链（CS0165 实证：CI 41972559016
        // 即 hotkey 在调用点之后声明而红）——捕获变量必须先于启动段调用点赋值。
        Windows.SettingsWindow? settingsWindow = null;
        var hotkey = Services.GetRequiredService<HotkeyService>();
        runtime.Bus.Subscribe<WidgetStateChanged>(evt => Dispatcher.EnqueueGuarded(() =>
        {
            _lastStates[evt.State.WidgetId] = evt.State; // 窗缺席也留底：后建窗首推即带全量来源预览
            capsule?.NoteFetch(evt.State.FetchedAt);
            capsule?.UpdateSourcePreview(GroupSourcePreviews(runtime.Config.App, _lastStates)); // 勾掉的组件不进岛预览（ISLAND-RING-1）
            RecomputeIsland(); // ISLAND-D3：岛真实组件面吃实时数据流（状态表留底 → 计划重算）
        }));
        runtime.Bus.Subscribe<AggregateStatusChanged>(status => Dispatcher.EnqueueGuarded(() =>
        {
            // 岛/胶囊消费面接组件中心（ISLAND-RING-1 扩围①）：勾掉的组件不进岛的灯/徽标/环/条/横幅
            //（Core CapsuleAggregateFilter 单源；托盘灯不受影响——聚合链恒走全量）
            capsule?.UpdateStatus(status); // 隐藏组件已在聚合源头过滤（StatusAggregator 隐藏集，ISLAND-RING-1）
            // 托盘灯口径统一：Info 归 Ok，纯 Info 不再上蓝灯（与看板 chip/岛灯同口径）。
            tray.SetSeverity(StatusFacts.Normalize(status.Overall)); // 托盘灯/提示不随胶囊窗存废——聚合链恒走
            tray.SetTip(BuildTrayTip(status));
            // ISLAND-D3 岛上下文采样（同 BuildTrayTip 计数口径）：环/条份额=ok 占比、徽标=warn+err
            var (ok, warn, error) = StatusFacts.Counts(
                status.Counts.SelectMany(kv => Enumerable.Repeat(kv.Key, kv.Value)));
            var total = ok + warn + error;
            // BEACON-ISLAND-AA-1 B2：无数据（total==0）份额归 0 + NoData 标记——空轨道才是真值，
            // 旧 1.0 兜底把零数据画成整圆/满条=假健康（Core IslandAggregateFacts 单源）。
            _islandOkShare = IslandAggregateFacts.OkShare(ok, warn, error);
            _islandNoData = IslandAggregateFacts.NoData(ok, warn, error);
            _islandAbnormal = warn + error;
            _islandOverall = StatusFacts.Normalize(status.Overall);
            RecomputeIsland();
        }));
        // 悬浮岛未读徽标喂数（§7 Phase 2）：通知引擎出新记录即刷新（UnreadCount 现读，标记已读回放同链生效）
        runtime.Bus.Subscribe<NotificationRaised>(_ => Dispatcher.EnqueueGuarded(() =>
        {
            _islandUnread = runtime.Notifications.UnreadCount;
            capsule?.UpdateBadge(runtime.Notifications.UnreadCount);
            RecomputeIsland();
        }));
        tray.RefreshAllRequested += () => Dispatcher.EnqueueGuarded(runtime.RefreshAll);

        // master-plan §9 睡眠唤醒自愈：挂起期间轮询停摆，唤醒（PBT_APMRESUMEAUTOMATIC 必发）立即补一轮刷新，
        // 不等下个周期；message-only 窗收不到电源广播，走 RegisterSuspendResumeNotification 定向注册。
        // Explorer 重启的托盘恢复在 TrayIconService（TaskbarCreated），此处只管唤醒补刷。
        var messageWindow = Services.GetRequiredService<Infrastructure.Win32MessageWindow>();
        _suspendResumeRegistration = Infrastructure.NativeMethods.RegisterSuspendResumeNotification(
            messageWindow.Hwnd, Infrastructure.NativeMethods.DEVICE_NOTIFY_WINDOW_HANDLE);
        messageWindow.MessageReceived += (msg, wParam, _) =>
        {
            if (msg == Infrastructure.NativeMethods.WM_POWERBROADCAST
                && wParam.ToInt64() == Infrastructure.NativeMethods.PBT_APMRESUMEAUTOMATIC)
            {
                Dispatcher.EnqueueGuarded(runtime.RefreshAll);
            }
        };

        // 初值渲染（空集 = Success 基线），再启动调度（首轮拉取立即 kick）。
        // 胶囊窗懒建口径：showCapsule=false（CI 缺省）零置顶窗；EnsureCapsule 内已做初值
        // 渲染（快照+徽标），此处不再重复推。
        var snapshot = runtime.Aggregator.Snapshot();
        if (runtime.Config.App.ShowCapsule || runtime.Config.App.CapsuleIsland)
        {
            EnsureCapsule(); // 岛开也建窗（悬浮岛是胶囊窗形态，独立于 showCapsule）
        }
        else
        {
            _logger.LogInformation("showCapsule=false：胶囊窗不实例化（置顶窗零残留，UIA 友好）。");
        }
        tray.SetSeverity(StatusFacts.Normalize(snapshot.Overall)); // Info 归 Ok，与聚合订阅链同口径
        tray.SetTip(BuildTrayTip(snapshot));
        runtime.Host.Start();
        _activePollInterval = runtime.Config.App.PollIntervalSeconds; // 与调度器在用值对齐（设置改动检测基线）
        ScheduleDebugCrashInjection(); // debug 注入面：BEACON_DEBUG_CRASH=<秒> 延迟抛未处理异常（行 24 崩溃兜底演练），缺省零行为

        // B-701：L0 悬浮组件（主屏单实例宿主或独立悬浮框两形态；多显示器分配随 B-703 位置持久化）。
        // 数量悬浮窗默认开（2026-10-11 用户令翻转，2026-10-08 的一次性强制置关迁移已随默认撤除）
        if (Infrastructure.MonitorService.Primary() is { } primaryMonitor)
        {
            if (runtime.Config.App.PinDisplayMode == "floating")
            {
                // 独立悬浮框：每钉选组件一窗，桌面任意拖放、位置按组件各记
                _floatingHost = new Windows.FloatingTileHost(runtime, primaryMonitor, toast);
                _floatingHost.TileActivated += () => Dispatcher.EnqueueGuarded(ToggleBoard); // L0 点击下钻 L2（RFC §6.2.7；经看板载体开关）
                _floatingHost.Initialize();
                // 产品拍板：数值/额度类不上悬浮窗（信息密度低）——悬浮形态下同时挂宿主面板承载这些钉选（数据不删）；
                // 信息密集组件（FloatingSupported，趋势图/灯组）上线后悬浮窗与面板混排。
                if (runtime.Config.Widgets.Any(w => w.Pinned
                    && WidgetDisplayPolicy.PanelCarries(
                        runtime.Resolver.Resolve(w.Type)?.Descriptor,
                        runtime.Config.App.NumericFloatingEnabled,
                        floatingMode: true,
                        floatingEligible: _floatingHost.IsFloatingEligible(w.Type))))
                {
                    _pinnedHost = new Windows.PinnedHostWindow(runtime, primaryMonitor);
                    _pinnedHost.TileActivated += () => Dispatcher.EnqueueGuarded(ToggleBoard); // 经看板载体开关
                    _pinnedHost.Initialize();
                }
            }
            else
            {
                _pinnedHost = new Windows.PinnedHostWindow(runtime, primaryMonitor);
                _pinnedHost.TileActivated += () => Dispatcher.EnqueueGuarded(ToggleBoard); // L0 点击下钻 L2（RFC §6.2.7；经看板载体开关）
                _pinnedHost.Initialize();
            }
        }

        // 批8 2026-10-10：uiOpacity 统一来源——L0 两形态宿主与 L2 面板与胶囊同值
        // （胶囊上方已应用；此前只应用胶囊而胶囊默认关=调透明度肉眼零变化的根因）
        _pinnedHost?.ApplyOpacity(runtime.Config.App.UiOpacity);
        _floatingHost?.ApplyOpacity(runtime.Config.App.UiOpacity);
        quickPanel.ApplyOpacity(runtime.Config.App.UiOpacity);

        // 置顶哨兵：右键菜单/开始菜单/任意应用抢前台会重排 topmost 带，NOACTIVATE 悬浮窗
        // （胶囊/L0 宿主）会被盖住或挤出——前台与菜单事件后自动钉回（尊重 showCapsule 门控）
        _topmostGuard = new TopmostGuard();
        // 胶囊窗懒建：访问器取现值，窗缺席回 Zero/不放行——哨兵对 Zero 句柄天然跳过（TopmostGuard 契约）
        // IsGuardVisible = 用户显隐意愿 且 非全屏避让中（岛在全屏前台时退场，哨兵不得把它 Show 回来）
        _topmostGuard.Watch(() => capsule?.Hwnd ?? IntPtr.Zero, () => capsule is { } cap && cap.IsGuardVisible);
        // 边带紧随胶囊注册（同事件先钉岛再钉带）：环带必须恒在岛窗正上层，内半环才盖得住 region 硬切边
        _topmostGuard.Watch(() => capsule?.EdgeBandHwnd ?? IntPtr.Zero, () => capsule is { } cap && cap.IsGuardVisible && cap.EdgeBandAlive);
        if (_pinnedHost is { } host)
        {
            _topmostGuard.Watch(() => host.Hwnd, () => true);
        }
        if (_floatingHost is { } floating)
        {
            _topmostGuard.WatchAll(() => floating.Hwnds, () => true); // 窗集动态，哨兵按现值重钉
        }

        // B-103：全局热键（config.json 可改，B-801 提供设置 UI）
        var config = Services.GetRequiredService<Storage.AppConfigFile>().Load();

        // B-104：开机自启对齐（config.LaunchOnStartup 为准）
        Services.GetRequiredService<StartupService>().SyncWith(config.LaunchOnStartup);

        // hotkey 已前置声明（CS0165 捕获链，见启动段注释）；此处只做注册
        hotkey.Triggered += ToggleBoard; // 看板载体开关：关=不可唤起、已开即收
        if (!hotkey.Register(string.IsNullOrWhiteSpace(config.Hotkey) ? "Ctrl+Alt+B" : config.Hotkey))
        {
            tray.ShowBalloon("Beacon", UiStrings.AppBalloonHotkeyFailed(config.Hotkey), Infrastructure.NativeMethods.NIIF_WARNING);
        }

        // B-801：Settings 窗口（托盘入口，单例）。常规项落库即存 config.json，经 ApplySettingsEffects
        // 重挂热键/对齐自启/胶囊显隐与透明度（主题走 App 构造器，重启生效）；组件增删与钉选重建 L0。
        void ApplySettingsEffects()
        {
            var appConfig = runtime.Config.App;
            if (!string.IsNullOrWhiteSpace(appConfig.Hotkey) && appConfig.Hotkey != hotkey.Current)
            {
                // SET-UX-11：失败保留原有效绑定——Register 内部先试挂临时槽，失败旧键原样（不再先 Unregister）；
                // 失败时 config 回写为实际生效值（存档与绑定一致），原因与生效值反馈到设置页控件旁。
                var attempted = appConfig.Hotkey;
                if (hotkey.Register(appConfig.Hotkey))
                {
                    settingsWindow?.ReportHotkeyState(ok: true, attempted, hotkey.Current);
                }
                else
                {
                    if (hotkey.Current.Length > 0)
                    {
                        appConfig.Hotkey = hotkey.Current;
                        runtime.Config.SaveApp();
                    }
                    tray.ShowBalloon("Beacon", UiStrings.AppBalloonHotkeyFallback(attempted, hotkey.Current), Infrastructure.NativeMethods.NIIF_WARNING);
                    settingsWindow?.ReportHotkeyState(ok: false, attempted, hotkey.Current);
                }
            }
            Services.GetRequiredService<StartupService>().SyncWith(appConfig.LaunchOnStartup);
            // 胶囊窗懒建开关即时生效（回归修复口径）：开=EnsureCapsule 即建即显；关=彻底 Close 摘除
            // 置顶窗（再开再建，位置走持久化布局）。悬浮岛是胶囊窗的形态开关（SetIslandMode），
            // 但岛有自己的展示意图——岛开时即使经典胶囊关着也要建窗显岛（2026-11-06 用户实测：
            // 只开悬浮岛看不到岛，根因=此处仅 showCapsule 门控建窗）。
            if (appConfig.ShowCapsule || appConfig.CapsuleIsland)
            {
                var cap = EnsureCapsule();
                cap.SetVisible(true);
                cap.SetIslandMode(appConfig.CapsuleIsland); // 悬浮岛形态开关即时生效（§7 Phase 2）：切形态重贴锚点
            }
            else if (capsule is { } staleCapsule)
            {
                staleCapsule.Close();
                capsule = null;
                _capsule = null; // 退出清理引用同步摘除
            }
            capsule?.ApplyOpacity(appConfig.UiOpacity);
            // BEACON-THEME-001: re-root live windows from config (ThemeResource surfaces follow the
            // root element in one pass). Same-value resets are no-ops, so replaying on every
            // settings-apply is safe; static ThemeColors surfaces repaint via ThemeRuntime.Changed.
            Windows.ThemeColors.ApplyRootTheme(capsule?.Content as FrameworkElement, appConfig.Theme);
            Windows.ThemeColors.ApplyRootTheme(_quickPanel?.Content as FrameworkElement, appConfig.Theme);
            Windows.ThemeColors.ApplyRootTheme(settingsWindow?.Content as FrameworkElement, appConfig.Theme);
            // 看板载体关闭（ISLAND-RING-1 扩围②）：已开即收（唤起面统一走 ToggleBoard 门）
            if (!CarrierCatalog.BoardEnabled(appConfig))
            {
                quickPanel.Hide();
            }
            _pinnedHost?.ApplyEdgeCollapseSetting(); // 贴边收起开关即时生效（2026-10-14 用户单③）：关=已收起的立刻弹回
            // 批8 2026-10-10：透明度实时生效——四类悬浮面统一读 config.uiOpacity（此前只应用胶囊）
            _pinnedHost?.ApplyOpacity(appConfig.UiOpacity);
            _floatingHost?.ApplyOpacity(appConfig.UiOpacity);
            quickPanel.ApplyOpacity(appConfig.UiOpacity);
            // 检查频率变更 → 重建调度注册（新间隔立即生效；未变不动——避免设置页随便一改就全量重拉）
            if (appConfig.PollIntervalSeconds != _activePollInterval)
            {
                _activePollInterval = appConfig.PollIntervalSeconds;
                _logger.LogInformation("检查频率变更为 {PollSeconds}s（0=按档位）——重建调度。", appConfig.PollIntervalSeconds);
                runtime.ReloadWidgets();
            }
            // B-805：调色即时生效——托盘/胶囊/L0 用最新快照按新色表重渲染（UiPalette 实时读 config）
            var snapshot = runtime.Aggregator.Snapshot();
            capsule?.UpdateStatus(snapshot); // 隐藏组件已在聚合源头过滤（ISLAND-RING-1）
            tray.SetSeverity(StatusFacts.Normalize(snapshot.Overall)); // Info 归 Ok，与聚合订阅链同口径
            tray.SetTip(BuildTrayTip(snapshot));
            // L0 重建两宿主各自兜异常：面板重建失败若拖着悬浮窗不重建（或反之），
            // 单点异常即造成残留窗——各救各的（2026-10-09 白板残留批教训）。
            try
            {
                _pinnedHost?.ReloadTiles();
            }
            catch (Exception reloadFailure)
            {
                _logger.LogError(reloadFailure, "面板宿主重建失败：{Message}", reloadFailure.Message);
            }
            try
            {
                _floatingHost?.ReloadTiles();
            }
            catch (Exception reloadFailure)
            {
                _logger.LogError(reloadFailure, "悬浮宿主重建失败：{Message}", reloadFailure.Message);
            }
        }

        void OpenSettings(string? moduleKey = null)
        {
            if (settingsWindow is { } open)
            {
                if (moduleKey is { } directKey)
                {
                    open.OpenModule(directKey); // 已开着：直达指定模块（托盘「组件中心」）
                }
                open.Activate();
                return;
            }
            try
            {
                settingsWindow = new Windows.SettingsWindow(runtime);
                settingsWindow.Closed += (_, _) => settingsWindow = null;
                settingsWindow.SettingsApplied += ApplySettingsEffects;
                settingsWindow.PinsChanged += () => Dispatcher.EnqueueGuarded(() => { _pinnedHost?.ReloadTiles(); _pinnedHost?.ReloadLayout(); _floatingHost?.ReloadTiles(); runtime.Aggregator.Republish(); capsule?.RefreshComponents(); RecomputeIsland(); }); // ReloadLayout：设置页桌面布局区改共享布局即时重排（组件中心显隐同路径联动）；Republish+RefreshComponents：隐藏组件/岛进度环条勾选即时生效（ISLAND-RING-1）；RecomputeIsland：岛展示方式/上岛勾选落库即重算（ISLAND-D1..D2）
                settingsWindow.Activate();
                if (moduleKey is { } key)
                {
                    settingsWindow.OpenModule(key); // 托盘「组件中心」直达设置 → 组件中心模块
                }
            }
            catch (Exception exception)
            {
                // 设置创建失败必须可感知：落日志 + 托盘气泡，不再静默（2026-10-08 用户实测点击无响应的教训）
                settingsWindow = null;
                _logger.LogError(exception, "设置窗口创建失败：{Message}", exception.Message);
                tray.ShowBalloon(UiStrings.AppBalloonSettingsFailedTitle, exception.Message);
            }
        }
        tray.SettingsRequested += () => Dispatcher.EnqueueGuarded(() => OpenSettings());
        // 组件中心（Component Center）：托盘直达设置 → 组件中心模块（勾选显隐，主入口）
        tray.ComponentsRequested += () => Dispatcher.EnqueueGuarded(() => OpenSettings("components"));
        // master-plan §3.1：胶囊右键直达设置（批3-补28）——须在 OpenSettings/hotkey 声明之后挂（CS0165）
        // 胶囊窗懒实例化工厂（回归 41958504066/41963265872 修复）：构造 + 事件接线 + 定形态 + 显窗一步到位。
        // Activate 在此显式路径（构造函数不激活/不置顶——置顶窗只在用户开关放行时存在）。
        Windows.CapsuleWindow EnsureCapsule()
        {
            if (capsule is { } existing)
            {
                return existing;
            }
            var created = new Windows.CapsuleWindow(Services.GetRequiredService<ShellStateStore>(), runtime.Config);
            capsule = created;
            _capsule = created; // 退出清理用
            created.OpenPanelRequested += () => Dispatcher.EnqueueGuarded(ToggleBoard); // 经看板载体开关（岛点击唤起看板）
            created.SettingsRequested += () => Dispatcher.EnqueueGuarded(() => OpenSettings());
            created.IslandWidgetActivated += widgetId => Dispatcher.EnqueueGuarded(() => OpenIslandTarget(widgetId)); // ISLAND-D4：岛真实组件面单击下钻
            created.SetIslandMode(runtime.Config.App.CapsuleIsland); // Activate 前定形态，OnLoaded 按岛锚点落位
            created.Activate();
            created.ApplyOpacity(runtime.Config.App.UiOpacity); // B-801：界面透明度启动即生效
            // 初值恢复（懒建窗不能等下一轮事件）：留底状态回放 → 快照渲染 → 未读徽标 → 岛计划。
            // 设置页中途开胶囊时，新窗必须立即带上当前聚合/来源预览/取数时间/未读数。
            foreach (var state in _lastStates.Values)
            {
                created.NoteFetch(state.FetchedAt);
            }
            if (_lastStates.Count > 0)
            {
                created.UpdateSourcePreview(GroupSourcePreviews(runtime.Config.App, _lastStates));
            }
            created.UpdateStatus(runtime.Aggregator.Snapshot());
            created.UpdateBadge(runtime.Notifications.UnreadCount);
            _islandUnread = runtime.Notifications.UnreadCount;
            RecomputeIsland(); // 岛计划初推（虚拟环/条 + 上岛白名单真实面，首帧即带全量）
            return created;
        }

        // --settings 启动参数：装配完成即开设置页（CI 视觉取证/装机排查入口，与托盘入口同一 OpenSettings 路径）
        var args = Environment.GetCommandLineArgs();
        if (args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
        {
            Dispatcher.EnqueueGuarded(() => OpenSettings());
        }
        // --board：装机/界面排查直达看板，省去每次点托盘或胶囊（与 ToggleBoard 同一入口，载体开关照常生效）。
        if (args.Any(a => a.Equals("--board", StringComparison.OrdinalIgnoreCase)))
        {
            Dispatcher.EnqueueGuarded(ToggleBoard);
        }

        _logger.LogInformation("Beacon started (tray resident, no main window).");

        // B-806：启动后延迟自检一次（GitHub 未认证 60 次/小时/IP，不做得更勤；
        // 结果缓存进程生命周期，手动「检查更新」强刷；手动先查过 → 缓存命中不再打网络）
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(20));
                await runtime.UpdateCheck.CheckAsync(force: false);
            }
            catch (Exception autoCheckFailure)
            {
                _logger.LogWarning(autoCheckFailure, "启动自检更新失败（已降级，不影响主流程）");
            }
        });
    }

    /// <summary>
    /// 确定式退出：Application.Exit 在自驻留 Win32 消息窗（托盘/热键）下不保证进程终结，
    /// 表现为「Exit 要点两次」。显式清理（托盘图标/热键/哨兵/窗口）后 Environment.Exit 收尾。
    /// </summary>
    private void ShutdownApp()
    {
        ShutdownCore();
    }

    /// <summary>
    /// 自更新专用退出：updater helper 已启动后调用。先优雅清理再退出，让 OS 释放单实例 Mutex，
    /// helper 才能等PID消失后替换 exe 并拉起新版本。与托盘 Exit 共用同一套清理，避免两处漂移。
    /// </summary>
    internal void ShutdownForUpdate()
    {
        _logger?.LogInformation("自更新：准备退出以替换程序文件");
        ShutdownCore();
    }

    private void ShutdownCore()
    {
        try
        {
            if (_suspendResumeRegistration != IntPtr.Zero)
            {
                Infrastructure.NativeMethods.PowerUnregisterSuspendResumeNotification(_suspendResumeRegistration);
                _suspendResumeRegistration = IntPtr.Zero;
            }
            _topmostGuard?.Dispose();
            Services.GetRequiredService<HotkeyService>().Unregister();
            Services.GetRequiredService<TrayIconService>().Dispose(); // 先摘托盘图标
            _quickPanel?.Hide();
            _capsule?.Close();
            _pinnedHost?.Close();
            _floatingHost?.Close();
        }
        catch
        {
            // 退出清理不抛——任何一步失败都要保证进程终结
        }
        Environment.Exit(0);
    }

    /// <summary>L3 详情窗（B-603）：每 Widget 一窗，重复请求前置激活。</summary>
    private void OpenDetail(BeaconRuntime runtime, Beacon.Core.Models.WidgetState state)
    {
        try
        {
            if (_detailWindows.TryGetValue(state.WidgetId, out var existing))
            {
                existing.Activate();
                return;
            }
            var window = new Windows.DetailWindow(state, runtime, () => _detailWindows.Remove(state.WidgetId));
            _detailWindows[state.WidgetId] = window;
            window.Activate();
        }
        catch (Exception exception)
        {
            // UIA 行 Invoke（场景 U）的 provider 侧异常对客户端只回裸 HRESULT（E_INVALIDARG →
            // 「Value does not fall within the expected range」），且 UnhandledException 不收 UIA
            // 回调链内的异常——详情窗构造现场唯一可观测点在此：落日志后再抛，红跑日志尾巴直读堆栈。
            _logger.LogError(exception, "打开 L3 详情窗失败（widget={WidgetId}）", state.WidgetId);
            throw;
        }
    }

    /// <summary>托盘提示文本（B-503）：分级计数 + 离线连接数。</summary>
    private static string BuildTrayTip(Beacon.Core.Events.AggregateStatusChanged status)
    {
        var (ok, warn, error) = StatusFacts.Counts(
            status.Counts.SelectMany(kv => Enumerable.Repeat(kv.Key, kv.Value)));
        var tip = $"Beacon · {ok} ok / {warn} warn / {error} error";
        return status.OfflineConnections > 0 ? $"{tip} · {status.OfflineConnections} offline" : tip;
    }

    /// <summary>胶囊悬停预览聚合（2026-10-29 UI 升级）：按来源（QuickPanelFilter 同口径）分组，
    /// 组内取最差级别及其摘要；排序=最差在前、同档按名序。组件中心勾掉的组件不进预览（ISLAND-RING-1）。</summary>
    private static List<Windows.CapsuleWindow.SourcePreviewRow> GroupSourcePreviews(
        AppConfig app,
        IReadOnlyDictionary<string, WidgetState> states)
        => states.Values
            .Where(state => !ComponentCenterCatalog.IsHidden(app, state.WidgetId))
            .GroupBy(state => QuickPanelFilter.SourceKey(state.WidgetType))
            .Select(group =>
            {
                var worst = group.OrderByDescending(state => state.Severity).First();
                return new Windows.CapsuleWindow.SourcePreviewRow(QuickPanelFilter.SourceLabelForKey(group.Key), worst.Severity, worst.Summary);
            })
            .OrderByDescending(row => row.Worst)
            .ThenBy(row => row.Source, StringComparer.Ordinal)
            .ToList();

    /// <summary>Toast 点击激活路由（B-501）：有 DetailUrl 直接深链，L3 详情窗就绪（B-603）前回退浏览器；否则唤出 L2。</summary>
    private void OpenToastTarget(ToastActivation activation)
    {
        try
        {
            if (!string.IsNullOrEmpty(activation.DetailUrl))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(activation.DetailUrl) { UseShellExecute = true });
                return;
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "打开 Toast 深链失败：{Url}", activation.DetailUrl);
        }
        ToggleBoard(); // 经看板载体开关（Toast 回退唤起）
    }

    /// <summary>看板唤起统一入口（ISLAND-RING-1 扩围②，2026-11-07 用户令「展示载体统一选择」）：
    /// 载体关=不可唤起且已开即收；开=照常 toggle。全部唤起面（热键/托盘/岛点击/L0 下钻/Toast 回退）
    /// 走这一个门——勾选变化 → 窗口出现/消失的行为面。</summary>
    private void ToggleBoard()
    {
        // 看板载体开关读运行时实时配置（BeaconRuntime.Config 即 JsonConfigurationStore——此前经 DI
        // 解析该服务，但 BuildServices 从未注册它，任何唤起面（热键/托盘/岛点击/L0 下钻/Toast 回退）
        // 都抛 InvalidOperationException「No service for type 'Beacon.Storage.JsonConfigurationStore'」——
        // 回归源自 ad7043f ISLAND-RING-1 扩围②）。
        if (_runtime is not { } runtime)
        {
            return; // 启动段尚未装配（理论不可达：所有唤起面都在 runtime 装配后挂接）
        }
        if (!CarrierCatalog.BoardEnabled(runtime.Config.App))
        {
            _quickPanel?.Hide();
            return;
        }
        _quickPanel?.Toggle();
    }

    /// <summary>岛计划重算并推送（ISLAND-D1..D3，2026-11-09 用户令）：聚合岛上下文（未读/异常/份额/
    /// 总体级别）+ 实时配置（展示方式/上岛白名单/隐藏集）+ 状态表 → IslandDisplayPlan.Compute →
    /// capsule.UpdateIslandPlan。全部决策 Core（红先行可测），App 只采样与派发；
    /// 轮播档且候选池>1 时维持节拍，否则停表（单面/堆叠档无轮转）。</summary>
    private void RecomputeIsland()
    {
        if (_runtime is not { } runtime || _capsule is not { } capsule)
        {
            return; // 启动段未装配 / 无胶囊窗（经典形态懒建，岛开才建）
        }
        var plan = IslandDisplayPlan.Compute(
            runtime.Config.App,
            runtime.Config.Widgets,
            _lastStates,
            new IslandContext(_islandUnread, _islandAbnormal, _islandOkShare, _islandOverall, _islandNoData),
            _islandCarouselTick);
        capsule.UpdateIslandPlan(plan);
        UpdateCarouselTimer(plan.Mode == IslandDisplayPlan.ModeCarousel && plan.Faces.Count + plan.OverflowCount > 1);
    }

    /// <summary>轮播节拍启停（ISLAND-D1 徽标+轮播）：active 且未挂表 → 4 秒一拍轮转下标并重算；
    /// 停用/单面池 → 停表清引用（模式切换即时生效，节拍零残留）。</summary>
    private void UpdateCarouselTimer(bool active)
    {
        if (active)
        {
            if (_islandCarouselTimer is null)
            {
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                timer.Tick += (_, _) =>
                {
                    _islandCarouselTick++;
                    RecomputeIsland();
                };
                timer.Start();
                _islandCarouselTimer = timer;
            }
        }
        else if (_islandCarouselTimer is not null)
        {
            _islandCarouselTimer.Stop();
            _islandCarouselTimer = null;
        }
    }

    /// <summary>岛真实组件面单击路由（ISLAND-D4，2026-11-09 用户令）：critical 且有深链 → 直达处置
    /// 入口（上游处置页，Toast 深链同口径）；否则看板定位到该组件所属来源（来源过滤=组件级定位的
    /// 最小粒度）；看板载体关=已开即收（ToggleBoard 门同口径）。</summary>
    private void OpenIslandTarget(string widgetId)
    {
        if (_runtime is not { } runtime)
        {
            return;
        }
        var state = _lastStates.GetValueOrDefault(widgetId);
        if (state is { Severity: Severity.Critical } && !string.IsNullOrEmpty(state.DetailUrl))
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(state.DetailUrl) { UseShellExecute = true });
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "打开岛组件深链失败：{Url}", state.DetailUrl);
            }
        }
        if (!CarrierCatalog.BoardEnabled(runtime.Config.App))
        {
            _quickPanel?.Hide();
            return;
        }
        var widget = runtime.Config.FindWidget(widgetId);
        var sourceKey = QuickPanelFilter.SourceKey(state?.WidgetType ?? widget?.Type ?? widgetId);
        _quickPanel?.RevealSource(sourceKey);
    }

    private static IServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<SingleInstanceGuard>();
        services.AddSingleton<Win32MessageWindow>();
        services.AddSingleton<TrayIconService>();
        services.AddSingleton<ToastNotificationService>();
        services.AddSingleton<Core.Abstractions.INotificationSink>(sp => sp.GetRequiredService<ToastNotificationService>());
        services.AddSingleton<HotkeyService>();
        services.AddSingleton<StartupService>();
        services.AddSingleton<SelfUpdateService>();
        services.AddSingleton<Storage.AppConfigFile>();
        services.AddSingleton<ShellStateStore>();
        services.AddSingleton<IUiDispatcher>(new UiDispatcher(Instance!.Dispatcher));
        services.AddLogging(builder => builder
            .SetMinimumLevel(LogLevel.Information)
            .AddSimpleConsole(options =>
            {
                options.SingleLine = true;
                options.TimestampFormat = "HH:mm:ss ";
            })
            .AddProvider(new FileLoggerProvider()));
        return services.BuildServiceProvider();
    }
}
