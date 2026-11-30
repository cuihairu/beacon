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
}
