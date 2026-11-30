using System.Globalization;

namespace Beacon.Core.Services;

/// <summary>
/// 界面文案目录（2026-10-14 用户单②：看板缺中文 + 托盘菜单随语言切换）。
/// 本仓此前无 i18n 机制（src/ 与 docs/ 全量 grep Localization/LocalizedString/I18n 零命中）——
/// 这就是唯一一套：看板（QuickPanelWindow）、托盘菜单（TrayIconService）、设置页新增控件
/// 全部经此取词，不另起第二套。语言切换经 <see cref="LanguageChanged"/> 广播，订阅方重画文案。
/// 覆盖面 = 看板 + 托盘菜单 + 设置新增项；设置页存量中文文案未整体迁移（记录在案，后续单）。
/// </summary>
public static class UiStrings
{
    private const string En = "en";
    private const string Zh = "zh";

    private static readonly Dictionary<string, string> English = new()
    {
        ["board.notifications"] = "NOTIFICATIONS",
        ["board.markAllRead"] = "Mark all read",
        ["board.overview"] = "OVERVIEW",
        ["board.needsAttention"] = "NEEDS ATTENTION",
        ["board.running"] = "RUNNING",
        ["board.recentEvents"] = "RECENT EVENTS",
        ["board.timeline"] = "EVENT TIMELINE",
        ["board.allClear"] = "all clear",
        ["board.warnError"] = "{0} warn · {1} error",
        ["board.all"] = "All",
        ["board.timelineEmpty"] = "No events yet",
        ["board.notificationsEmpty"] = "You're all caught up",
        ["board.attentionEmpty"] = "No widgets need attention",
        ["board.filterEmpty"] = "No matches — try clearing the filter",
        ["board.clearFilter"] = "Clear filter",
        ["board.footerRunning"] = "Running {0}",
        ["board.footerOk"] = "Healthy {0}",
        ["board.footerHintActions"] = "Click for details · right-click to pin",
        ["board.footerHintWindow"] = "Drag header to move · edges resize · Esc closes",
        ["tray.openPanel"] = "Open Beacon",
        ["tray.notifications"] = "Notifications",
        ["tray.keepPanelOpen"] = "Keep Panel Open",
        ["tray.refreshAll"] = "Refresh All",
        ["tray.settings"] = "Settings",
        ["tray.components"] = "Component Center",
        ["tray.exit"] = "Exit",
        ["settings.language"] = "Language (board & tray apply immediately)",
        ["settings.languageAuto"] = "Auto (follow system)",
        ["settings.edgeCollapse"] = "Edge collapse (panel collapses to a strip at screen edge)",
        ["settings.capsuleIsland"] = "Floating island (capsule resident top-center)",
        ["feedback.offline"] = "Offline",
        ["feedback.error"] = "Error",
        ["feedback.empty"] = "No details",
        ["conn.githubLogin"] = "Sign in with GitHub",
        ["conn.githubRepos"] = "Pick repos to watch…",
        ["conn.githubLoginCancel"] = "Cancel GitHub sign-in",
        ["conn.githubRequesting"] = "Requesting a sign-in code from GitHub…",
        ["conn.githubPrompt"] = "Open {0} in your browser and enter code {1}. Waiting for authorization…",
        ["conn.githubSucceeded"] = "GitHub sign-in complete — token saved, you can now pick repos to watch.",
        ["conn.githubDenied"] = "GitHub sign-in was denied.",
        ["conn.githubExpired"] = "The sign-in code expired. Start again for a new code.",
        ["conn.githubFailed"] = "GitHub sign-in failed: {0}",
        ["conn.githubNeedId"] = "Enter a connection name first.",
        ["conn.githubNeedLogin"] = "Sign in with GitHub first.",
        ["conn.repoPickerTitle"] = "Pick repos to watch",
        ["conn.repoPickerHint"] = "One CI widget (default branch, ci.yml) is created per selected repo. Reopen any time to add or remove.",
        ["conn.repoPickerEmpty"] = "No repositories found for this account.",
        ["conn.repoPickerApply"] = "Watch selected",
        ["conn.cancel"] = "Cancel",
        ["conn.repoPickerAdded"] = "{0} repo(s) now watched as CI widgets.",
        ["conn.mimoLogin"] = "Sign in with browser (captures console cookie)",
        ["conn.mimoLoginTitle"] = "Xiaomi MiMo sign-in",
        ["conn.mimoLoginNotice"] = "This window opens only platform.xiaomimimo.com. After you sign in, the console cookie (api-platform_ph) is read and stored encrypted (DPAPI); the window closes itself. Nothing else is read.",
        ["conn.mimoLoginSucceeded"] = "MiMo console cookie captured — usage card will populate.",
        ["conn.mimoLoginFailed"] = "MiMo sign-in window failed: {0}",
        ["conn.mimoLoginTimeout"] = "Sign-in window timed out (10 min). Start again if needed.",
        ["provider.step.source"] = "1. Data source",
        ["provider.step.display"] = "2. Display widget",
        ["provider.step.action"] = "3. Actions",
        ["provider.step.state.done"] = "done",
        ["provider.step.state.active"] = "active",
        ["provider.step.state.pending"] = "pending",
        ["provider.step.state.skipped"] = "skipped",
        ["provider.step.pickTypeFirst"] = "Pick a widget type in step 2 first, then configure its actions.",
        ["provider.step.noActions"] = "This widget type has no actions to configure — it is read-only, so two steps complete it. To attach a trigger anyway, add one on the Actions page scoped to this widget type.",
        ["provider.step.builtInHeading"] = "Built-in actions (appear in the detail window with state, nothing to configure):",
        ["provider.step.builtin.retryFailedJobs"] = "Retry failed jobs (when the run carries an id)",
        ["provider.step.builtin.cancelRun"] = "Cancel run (while running or queued)",
        ["provider.step.addHeading"] = "Add an action (saved scoped to this widget type)",
        ["provider.step.existingHeading"] = "Actions that apply to this type (globally scoped ones included):",
        ["provider.step.existingNone"] = "No actions configured for this type yet.",
        ["provider.step.scopeAll"] = "all widgets",
        ["provider.step.scopeType"] = "this type only",
        ["actions.type"] = "Type",
        ["actions.type.http"] = "HTTP request (trigger build / deploy)",
        ["actions.type.webhook"] = "Webhook (signed / with credentials)",
        ["actions.type.local.command"] = "Local command",
        ["actions.type.open.url"] = "Open link",
        ["actions.type.gh.workflow_dispatch"] = "Trigger GitHub workflow",
        ["actions.name"] = "Button label",
        ["actions.namePlaceholder"] = "Trigger build",
        ["actions.confirm"] = "Confirm before running",
        ["actions.scope"] = "Limit to widget types (empty = all widgets)",
        ["actions.url"] = "URL",
        ["actions.method"] = "Method (default GET)",
        ["actions.body"] = "Body (optional)",
        ["actions.command"] = "Command",
        ["actions.args"] = "Arguments (optional)",
        ["actions.workDir"] = "Working directory (optional)",
        ["actions.workflow"] = "Workflow (file name or id; optional when the widget state carries it)",
        ["actions.branch"] = "Branch (default main)",
        ["actions.save"] = "Save action",
        ["actions.needName"] = "✗ Enter a button label.",
        ["actions.needUrl"] = "✗ Enter a URL.",
        ["actions.needCommand"] = "✗ Enter a command.",
        ["actions.saved"] = "✓ Action \"{0}\" saved — open a tile's detail window to see the button.",
        ["actions.needsConfirm"] = "confirm",
        ["actions.listEmpty"] = "No custom actions yet. Saved actions appear in the ACTIONS section of a widget's detail window.",
        ["common.delete"] = "Delete",
    };

    private static readonly Dictionary<string, string> Chinese = new()
    {
        ["board.notifications"] = "通知",
        ["board.markAllRead"] = "全部已读",
        ["board.overview"] = "概览",
        ["board.needsAttention"] = "需要关注",
        ["board.running"] = "运行中",
        ["board.recentEvents"] = "最近事件",
        ["board.timeline"] = "事件动态",
        ["board.allClear"] = "一切正常",
        ["board.warnError"] = "{0} 警告 · {1} 错误",
        ["board.all"] = "全部",
        ["board.timelineEmpty"] = "暂无事件",
        ["board.notificationsEmpty"] = "通知已全部已读",
        ["board.attentionEmpty"] = "没有需要关注的组件",
        ["board.filterEmpty"] = "无匹配，试试清除过滤",
        ["board.clearFilter"] = "清除筛选",
        ["board.footerRunning"] = "运行中 {0}",
        ["board.footerOk"] = "正常 {0}",
        ["board.footerHintActions"] = "单击进详情 · 右键钉到桌面",
        ["board.footerHintWindow"] = "拖动顶部移动 · 边缘调整大小 · ESC 关闭",
        ["tray.openPanel"] = "打开 Beacon",
        ["tray.notifications"] = "通知中心",
        ["tray.keepPanelOpen"] = "面板常驻",
        ["tray.refreshAll"] = "全部刷新",
        ["tray.settings"] = "设置",
        ["tray.components"] = "组件中心",
        ["tray.exit"] = "退出",
        ["settings.language"] = "语言（看板与托盘即时生效）",
        ["settings.languageAuto"] = "自动（跟随系统）",
        ["settings.edgeCollapse"] = "贴边收起（拖到屏幕边缘收成细条）",
        ["settings.capsuleIsland"] = "悬浮岛形态（胶囊顶部居中常驻）",
        ["feedback.offline"] = "离线",
        ["feedback.error"] = "错误",
        ["feedback.empty"] = "暂无明细",
        ["conn.githubLogin"] = "使用 GitHub 登录",
        ["conn.githubRepos"] = "选择关注的仓库…",
        ["conn.githubLoginCancel"] = "取消 GitHub 登录",
        ["conn.githubRequesting"] = "正在向 GitHub 申请登录码…",
        ["conn.githubPrompt"] = "请在浏览器打开 {0} 并输入代码 {1}，等待授权…",
        ["conn.githubSucceeded"] = "GitHub 登录完成——令牌已保存，现在可以选择关注的仓库了。",
        ["conn.githubDenied"] = "GitHub 登录被拒绝。",
        ["conn.githubExpired"] = "登录码已过期，请重新发起获取新码。",
        ["conn.githubFailed"] = "GitHub 登录失败：{0}",
        ["conn.githubNeedId"] = "请先填写连接名称。",
        ["conn.githubNeedLogin"] = "请先完成 GitHub 登录。",
        ["conn.repoPickerTitle"] = "选择关注的仓库",
        ["conn.repoPickerHint"] = "每个选中的仓库生成一个 CI 组件（默认分支、ci.yml）；随时可重新打开增减。",
        ["conn.repoPickerEmpty"] = "该账号下没有可关注的仓库。",
        ["conn.repoPickerApply"] = "关注所选",
        ["conn.cancel"] = "取消",
        ["conn.repoPickerAdded"] = "已关注 {0} 个仓库的 CI 组件。",
        ["conn.mimoLogin"] = "浏览器登录（自动获取控制台 Cookie）",
        ["conn.mimoLoginTitle"] = "小米 MiMo 登录",
        ["conn.mimoLoginNotice"] = "本窗只打开 platform.xiaomimimo.com。登录成功后自动读取控制台 Cookie（api-platform_ph）并加密存储（DPAPI），窗口随即关闭；不读取其他任何内容。",
        ["conn.mimoLoginSucceeded"] = "MiMo 控制台 Cookie 已获取——套餐用量卡将正常出数。",
        ["conn.mimoLoginFailed"] = "MiMo 登录窗异常：{0}",
        ["conn.mimoLoginTimeout"] = "登录窗超时（10 分钟），需要时请重新发起。",
        ["provider.step.source"] = "1. 数据源",
        ["provider.step.display"] = "2. 展示组件",
        ["provider.step.action"] = "3. 动作",
        ["provider.step.state.done"] = "已完成",
        ["provider.step.state.active"] = "进行中",
        ["provider.step.state.pending"] = "待前序完成",
        ["provider.step.state.skipped"] = "两步组件，无需配置",
        ["provider.step.pickTypeFirst"] = "先在步骤②选择组件类型，再为其配置动作。",
        ["provider.step.noActions"] = "此组件类型没有可配置的动作——它是纯读数组件，两步即可完成。如仍想挂触发类动作，可到「自定义动作」页按组件类型添加。",
        ["provider.step.builtInHeading"] = "内置动作（详情窗随状态自动出现，无需配置）：",
        ["provider.step.builtin.retryFailedJobs"] = "重试失败的作业（运行记录带 run_id 时）",
        ["provider.step.builtin.cancelRun"] = "取消运行（运行中/排队中）",
        ["provider.step.addHeading"] = "添加动作（保存时自动限定到本类型）",
        ["provider.step.existingHeading"] = "已对本类型生效的动作（全局可见的也列出）：",
        ["provider.step.existingNone"] = "尚未为本类型配置动作。",
        ["provider.step.scopeAll"] = "全部组件可见",
        ["provider.step.scopeType"] = "仅本类型",
        ["actions.type"] = "类型",
        ["actions.type.http"] = "HTTP 请求（触发打包 / 部署）",
        ["actions.type.webhook"] = "Webhook（带签名 / 凭据）",
        ["actions.type.local.command"] = "本机命令",
        ["actions.type.open.url"] = "打开链接",
        ["actions.type.gh.workflow_dispatch"] = "触发 GitHub 工作流",
        ["actions.name"] = "按钮名",
        ["actions.namePlaceholder"] = "触发打包",
        ["actions.confirm"] = "执行前确认",
        ["actions.scope"] = "限定组件类型（可空 = 全部组件可见）",
        ["actions.url"] = "URL",
        ["actions.method"] = "Method（默认 GET）",
        ["actions.body"] = "Body（可空）",
        ["actions.command"] = "命令",
        ["actions.args"] = "参数（可空）",
        ["actions.workDir"] = "工作目录（可空）",
        ["actions.workflow"] = "工作流（文件名或 id；组件状态自带时可空）",
        ["actions.branch"] = "分支（默认 main）",
        ["actions.save"] = "保存动作",
        ["actions.needName"] = "✗ 请填写按钮名。",
        ["actions.needUrl"] = "✗ 请填写 URL。",
        ["actions.needCommand"] = "✗ 请填写命令。",
        ["actions.saved"] = "✓ 动作「{0}」已保存——点悬浮 tile 打开详情窗即可看到按钮。",
        ["actions.needsConfirm"] = "需确认",
        ["actions.listEmpty"] = "尚无自定义动作。保存后出现在组件详情窗（点悬浮 tile）的 ACTIONS 区。",
        ["common.delete"] = "删除",
    };

    private static IReadOnlyDictionary<string, string> _current = English;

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

    public static string BoardNotifications => Get("board.notifications");
    public static string BoardMarkAllRead => Get("board.markAllRead");
    public static string BoardOverview => Get("board.overview");
    public static string BoardNeedsAttention => Get("board.needsAttention");
    public static string BoardRunning => Get("board.running");
    public static string BoardRecentEvents => Get("board.recentEvents");
    public static string BoardTimeline => Get("board.timeline");
    public static string BoardAllClear => Get("board.allClear");
    public static string BoardWarnError => Get("board.warnError");
    public static string BoardAll => Get("board.all");
    public static string BoardTimelineEmpty => Get("board.timelineEmpty");
    public static string BoardNotificationsEmpty => Get("board.notificationsEmpty");
    public static string BoardAttentionEmpty => Get("board.attentionEmpty");
    public static string BoardFilterEmpty => Get("board.filterEmpty");
    public static string BoardClearFilter => Get("board.clearFilter");
    public static string BoardFooterRunning => Get("board.footerRunning");
    public static string BoardFooterOk => Get("board.footerOk");
    public static string BoardFooterHintActions => Get("board.footerHintActions");
    public static string BoardFooterHintWindow => Get("board.footerHintWindow");
    public static string TrayOpenPanel => Get("tray.openPanel");
    public static string TrayNotifications => Get("tray.notifications");
    public static string TrayKeepPanelOpen => Get("tray.keepPanelOpen");
    public static string TrayRefreshAll => Get("tray.refreshAll");
    public static string TraySettings => Get("tray.settings");
    public static string TrayComponents => Get("tray.components");
    public static string TrayExit => Get("tray.exit");
    public static string SettingsLanguage => Get("settings.language");
    public static string SettingsLanguageAuto => Get("settings.languageAuto");
    public static string SettingsEdgeCollapse => Get("settings.edgeCollapse");
    public static string SettingsCapsuleIsland => Get("settings.capsuleIsland");
    public static string FeedbackOffline => Get("feedback.offline");
    public static string FeedbackError => Get("feedback.error");
    public static string FeedbackEmpty => Get("feedback.empty");
    public static string ConnGitHubLogin => Get("conn.githubLogin");
    public static string ConnGitHubRepos => Get("conn.githubRepos");
    public static string ConnGitHubLoginCancel => Get("conn.githubLoginCancel");
    public static string ConnGitHubRequesting => Get("conn.githubRequesting");
    public static string ConnGitHubPrompt(string verificationUri, string userCode) => string.Format(CultureInfo.CurrentCulture, Get("conn.githubPrompt"), verificationUri, userCode);
    public static string ConnGitHubSucceeded => Get("conn.githubSucceeded");
    public static string ConnGitHubDenied => Get("conn.githubDenied");
    public static string ConnGitHubExpired => Get("conn.githubExpired");
    public static string ConnGitHubFailed(string detail) => string.Format(CultureInfo.CurrentCulture, Get("conn.githubFailed"), detail);
    public static string ConnGitHubNeedId => Get("conn.githubNeedId");
    public static string ConnGitHubNeedLogin => Get("conn.githubNeedLogin");
    public static string ConnRepoPickerTitle => Get("conn.repoPickerTitle");
    public static string ConnRepoPickerHint => Get("conn.repoPickerHint");
    public static string ConnRepoPickerEmpty => Get("conn.repoPickerEmpty");
    public static string ConnRepoPickerApply => Get("conn.repoPickerApply");
    public static string ConnCancel => Get("conn.cancel");
    public static string ConnRepoPickerAdded(int count) => string.Format(CultureInfo.CurrentCulture, Get("conn.repoPickerAdded"), count);
    public static string ConnMimoLogin => Get("conn.mimoLogin");
    public static string ConnMimoLoginTitle => Get("conn.mimoLoginTitle");
    public static string ConnMimoLoginNotice => Get("conn.mimoLoginNotice");
    public static string ConnMimoLoginSucceeded => Get("conn.mimoLoginSucceeded");
    public static string ConnMimoLoginFailed(string detail) => string.Format(CultureInfo.CurrentCulture, Get("conn.mimoLoginFailed"), detail);
    public static string ConnMimoLoginTimeout => Get("conn.mimoLoginTimeout");

    // —— Provider 三步向导（WIZARD-3STEP-1：数据源 → 展示 → 动作）——
    public static string ProviderStepSource => Get("provider.step.source");
    public static string ProviderStepDisplay => Get("provider.step.display");
    public static string ProviderStepAction => Get("provider.step.action");
    /// <summary>步骤状态词（done/active/pending/skipped，也作 UIA ItemStatus 供 CI 断言）。</summary>
    public static string ProviderStepStateText(string stateKey) => Get($"provider.step.state.{stateKey}");
    public static string ProviderStepPickTypeFirst => Get("provider.step.pickTypeFirst");
    public static string ProviderStepNoActions => Get("provider.step.noActions");
    public static string ProviderStepBuiltInHeading => Get("provider.step.builtInHeading");
    /// <summary>内置动作名：键为 WidgetActionCatalog 的 builtin.* 常量（provider.step.{key}）。</summary>
    public static string ProviderStepBuiltIn(string key) => Get($"provider.step.{key}");
    public static string ProviderStepAddHeading => Get("provider.step.addHeading");
    public static string ProviderStepExistingHeading => Get("provider.step.existingHeading");
    public static string ProviderStepExistingNone => Get("provider.step.existingNone");
    public static string ProviderStepScopeAll => Get("provider.step.scopeAll");
    public static string ProviderStepScopeType => Get("provider.step.scopeType");

    // —— 动作编辑器（自定义动作页与向导步骤③共用）——
    public static string ActionType => Get("actions.type");
    /// <summary>动作类型标签；未登记的类型原样返回（不露键名）。</summary>
    public static string ActionTypeLabel(string type)
        => Get($"actions.type.{type}") is { } label && !label.StartsWith("actions.type.", StringComparison.Ordinal) ? label : type;
    public static string ActionsName => Get("actions.name");
    public static string ActionsNamePlaceholder => Get("actions.namePlaceholder");
    public static string ActionsConfirm => Get("actions.confirm");
    public static string ActionsScope => Get("actions.scope");
    public static string ActionsUrl => Get("actions.url");
    public static string ActionsMethod => Get("actions.method");
    public static string ActionsBody => Get("actions.body");
    public static string ActionsCommand => Get("actions.command");
    public static string ActionsArgs => Get("actions.args");
    public static string ActionsWorkDir => Get("actions.workDir");
    public static string ActionsWorkflow => Get("actions.workflow");
    public static string ActionsBranch => Get("actions.branch");
    public static string ActionsSave => Get("actions.save");
    public static string ActionsNeedName => Get("actions.needName");
    public static string ActionsNeedUrl => Get("actions.needUrl");
    public static string ActionsNeedCommand => Get("actions.needCommand");
    public static string ActionsNeedsConfirm => Get("actions.needsConfirm");
    public static string ActionsListEmpty => Get("actions.listEmpty");
    public static string ActionsSaved(string name) => string.Format(CultureInfo.CurrentCulture, Get("actions.saved"), name);
    public static string CommonDelete => Get("common.delete");
}
