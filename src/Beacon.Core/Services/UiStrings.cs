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
        ["conn.type"] = "Type",
        ["conn.name"] = "Name (unique Id)",
        ["conn.usageEndpoint"] = "Usage endpoint (optional = shows the model catalog while the official quota API is closed)",
        ["conn.usageEndpointPlaceholder"] = "https://…/usage (GET + Bearer; a response containing percent/reset shows the quota card)",
        ["conn.consoleCookie"] = "Console cookie (optional; the widget shows plan usage only once it is saved)",
        ["conn.consoleCookiePlaceholder"] = "Browser F12 → Application → Cookies → value of api-platform_ph",
        ["conn.save"] = "Save connection",
        ["conn.cancelEdit"] = "Cancel editing",
        ["conn.update"] = "Update connection",
        ["conn.savedKeepPlaceholder"] = "Saved (leave blank to keep)",
        ["conn.err.noName"] = "✗ Enter a connection name.",
        ["conn.err.exists"] = "✗ Connection {0} already exists.",
        ["conn.err.secretWrite"] = "✗ Failed to save the secret: {0}",
        ["conn.err.consoleWrite"] = "✗ Failed to save the console cookie: {0}",
        ["conn.saved"] = "✓ Connection {0} saved.",
        ["conn.endpoint.default"] = "Endpoint (optional = official API)",
        ["conn.endpoint.bigmodel"] = "Endpoint (optional = official monitoring API; Z.AI users enter the international address)",
        ["conn.endpoint.ark"] = "Endpoint (optional = official gateway open.volcengineapi.com; usually no change needed)",
        ["conn.endpoint.jenkins"] = "Endpoint (required = Jenkins instance base URL, e.g. https://jenkins.example.com)",
        ["conn.endpoint.claude"] = "Session directory (optional = default ~/.claude/projects)",
        ["conn.endpoint.machine"] = "No endpoint needed (local data; leave blank)",
        ["conn.endpoint.herald"] = "Endpoint (required = Herald base URL, e.g. http://127.0.0.1:8080)",
        ["conn.endpoint.kimi"] = "Endpoint (optional = official usage API)",
        ["conn.endpoint.moonshot"] = "Endpoint (optional = official balance API api.moonshot.cn/v1/users/me/balance)",
        ["conn.endpoint.deepseek"] = "Endpoint (optional = official balance API)",
        ["conn.endpoint.mimo"] = "Endpoint (optional = inference domain token-plan-cn.xiaomimimo.com/v1)",
        ["conn.endpoint.qwen"] = "Endpoint (optional = Bailian compatible endpoint token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1)",
        ["conn.endpoint.sensenova"] = "Endpoint (optional = official credit pool API)",
        ["conn.endpoint.codex"] = "Session directory (optional = default ~/.codex/sessions)",
        ["conn.endpoint.copilot"] = "Endpoint (optional = official quota endpoint copilot_internal/user)",
        ["conn.endpoint.opencode"] = "Endpoint (optional = official Console Budgets API)",
        ["conn.endpoint.http"] = "Endpoint (required, e.g. the address of a LAN packaging tool)",
        ["conn.token.default"] = "Token (stored only in DPAPI; JSON keeps just the reference)",
        ["conn.token.github"] = "PAT (stored only in DPAPI; JSON keeps just the reference)",
        ["conn.token.jenkins"] = "user:apiToken (optional = anonymous read; create under Manage Jenkins → Users → API Token; stored only in DPAPI)",
        ["conn.token.bigmodel"] = "API key (stored only in DPAPI; sent as the raw key to the monitoring API)",
        ["conn.token.ark"] = "AccessKey:SecretKey (paste both separated by a colon; stored only in DPAPI; create under \"API access keys\" in the console)",
        ["conn.token.claude"] = "No credentials needed (leave blank)",
        ["conn.token.machine"] = "No credentials needed (leave blank)",
        ["conn.token.herald"] = "API key (optional = anonymous; required when Herald runs with auth.enabled; stored only in DPAPI)",
        ["conn.token.kimi"] = "API key (sk-kimi-*; stored only in DPAPI)",
        ["conn.token.moonshot"] = "API key (open platform key; stored only in DPAPI; sent as Bearer)",
        ["conn.token.deepseek"] = "API key (stored only in DPAPI)",
        ["conn.token.mimo"] = "API key (stored only in DPAPI; sent as Bearer)",
        ["conn.token.qwen"] = "API key (sk-sp- dedicated key; stored only in DPAPI; sent as Bearer)",
        ["conn.token.sensenova"] = "Console JWT (a session token, not an API key; stored only in DPAPI; the card asks for a fresh one after it expires)",
        ["conn.token.codex"] = "No credentials needed (leave blank)",
        ["conn.token.copilot"] = "PAT (needs the copilot scope; stored only in DPAPI)",
        ["conn.token.opencode"] = "API key (oc_sk; stored only in DPAPI; reading Budgets needs the All scope)",
        ["conn.token.http"] = "API key (optional; stored only in DPAPI; sent as the Bearer header by default, changeable in config.json)",
        ["conn.empty"] = "No connections yet.",
        ["conn.row.noCredential"] = " · no credential",
        ["conn.row.credentialSaved"] = " · credential saved",
        ["conn.row.disabled"] = " · disabled",
        ["conn.row.toggleName"] = "{0} enabled",
        ["conn.test"] = "Test",
        ["conn.edit"] = "Edit",
        ["conn.state.ok"] = "✓ Test passed",
        ["conn.state.degraded"] = "△ Degraded{0}",
        ["conn.state.failed"] = "✗ Test failed{0}",
        ["conn.state.saved"] = "Saved · Unverified",
        ["conn.detailSep"] = ": ",
        ["conn.test.noProvider"] = "✗ No provider for connection type {0}.",
        ["conn.test.ok"] = "✓ {0} connection OK — pick it in the widget wizard below, or use Quick add to put it on the board.",
        ["conn.test.degraded"] = "△ {0} degraded{1} — widgets can still be added from it.",
        ["conn.test.offline"] = "✗ {0} unreachable{1}.",
        ["conn.test.unauthorized"] = "✗ {0} authentication failed{1}; check the token.",
        ["conn.test.unknown"] = "✗ {0} unknown state{1}.",
        ["conn.test.failed"] = "✗ Test failed: {0}",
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
        // —— 组件向导（步骤②）/ 组件行 / 通知规则（设置页存量硬编码迁移批 1）——
        ["widget.type"] = "Type",
        ["widget.connection"] = "Connection",
        ["widget.tier"] = "Refresh tier",
        ["widget.tier.pr"] = "pr · 60 s (PR polling)",
        ["widget.tier.ci"] = "ci · 15 s (CI checks)",
        ["widget.tier.machine"] = "machine · 15 s (machine state)",
        ["widget.tier.agent"] = "agent · 10 s (agent sessions)",
        ["widget.tier.workflow"] = "workflow · 10 s (workflows)",
        ["widget.tier.static"] = "static · manual refresh",
        ["widget.tier.default"] = "default · 60 s (general default)",
        ["widget.interval"] = "This widget's refresh rate (unset = inherited)",
        ["widget.interval.inherit"] = "Follow refresh tier",
        ["widget.interval.30"] = "30 s",
        ["widget.interval.60"] = "1 min",
        ["widget.interval.120"] = "2 min",
        ["widget.interval.300"] = "5 min",
        ["widget.interval.900"] = "15 min",
        ["widget.interval.3600"] = "1 hour",
        ["widget.color"] = "Color override (optional #RRGGBB, applies to the status light)",
        ["widget.pin"] = "Pin to desktop",
        ["widget.add"] = "Add widget",
        ["widget.inheritHint"] = "Refresh inheritance: this widget's refresh rate > global default refresh interval (General page) > refresh tier; the \"manual refresh\" tier only fetches when you click refresh. When fetches fail repeatedly the runtime retries with exponential backoff and returns to the configured cadence once it recovers — backoff is not the configured rate.",
        ["widget.fieldDefault"] = "Default",
        ["widget.fieldRequired"] = " (required)",
        ["widget.err.noType"] = "✗ Pick a widget type.",
        ["widget.err.noConnection"] = "✗ Add a connection first.",
        ["widget.err.fieldRequired"] = "✗ {0} is required.",
        ["widget.err.color"] = "✗ Invalid color override (use #RRGGBB or #AARRGGBB).",
        ["widget.savedPinned"] = "✓ Widget {0} added and pinned to the desktop, fetching now (data within seconds).",
        ["widget.savedUnpinned"] = "✓ Widget {0} added (not pinned — turn on \"Pin\" in its row above to put it on the desktop).",
        ["widget.empty"] = "No widgets yet — add one with the wizard below; fields follow the widget type.",
        ["widget.row.pinned"] = " · pinned",
        ["widget.row.colorOverride"] = " · override {0}",
        ["widget.row.missingConnection"] = " · connection missing",
        ["widget.row.pin"] = "Pin",
        ["widget.tree"] = "Widget tree",
        ["widget.style"] = "Style",
        ["widget.instanceHeader"] = "Widget instance surface (click \"Widget tree\" on a widget row to load)",
        ["widget.instanceHeaderFor"] = "Widget instance surface · {0}",
        ["rules.none"] = "(no rules)",
        ["rules.sound"] = " · sound",
        ["rules.cooldown"] = " · cooldown {0:F0} min",
        ["rules.perThreshold"] = " · once per threshold",
        ["common.listSep"] = ", ",
        // —— Provider 页（三步向导所在页：能力句/空态句/推荐区/页头状态）——
        ["provider.actions"] = "Custom actions",
        ["provider.diagnose"] = "Diagnostics",
        ["provider.diagnoseHint"] = "Hop-by-hop diagnostic log: %APPDATA%\\Beacon\\logs\\beacon-*.log (one line per hop: quick add → fetch → field mapping → render; when a widget shows no data, read the newest file here first).",
        ["provider.importExport"] = "Import / export",
        ["provider.notificationRules"] = "Notification rules",
        ["provider.rulesHint"] = "Rules are customized through notificationRules in config.json; leave it empty to use the built-in defaults.",
        ["provider.quickGlm"] = "Add the GLM quota widget (example) in one click",
        ["provider.treeExpander"] = "Widget tree (advanced · declarative editing)",
        ["provider.reads.github"] = "Reads: Pull Requests list with check status, Actions run history.",
        ["provider.reads.jenkins"] = "Reads: latest build status and progress of Jenkins jobs.",
        ["provider.reads.machine"] = "Reads: local CPU/memory/network and Git repository state (no credentials, no network).",
        ["provider.reads.herald"] = "Reads: Herald incident ledger, feed health and failed deliveries.",
        ["provider.reads.bigmodel"] = "Reads: GLM Coding Plan quota remaining and the 5h/week/month reset windows.",
        ["provider.reads.ark"] = "Reads: Volcano Ark Coding Plan Pro quota remaining.",
        ["provider.reads.claude"] = "Reads: local Claude Code session statistics (no credentials).",
        ["provider.reads.kimi"] = "Reads: Kimi For Coding plan remaining (5h/week windows).",
        ["provider.reads.moonshot"] = "Reads: Moonshot open platform balance.",
        ["provider.reads.deepseek"] = "Reads: DeepSeek open platform balance.",
        ["provider.reads.mimo"] = "Reads: Xiaomi MiMo model catalog (the official usage endpoint is not open yet).",
        ["provider.reads.codex"] = "Reads: local OpenAI Codex session statistics (no credentials).",
        ["provider.reads.copilot"] = "Reads: Copilot plan quota and premium request usage.",
        ["provider.reads.opencode"] = "Reads: OpenCode Console Budgets monthly usage.",
        ["provider.reads.qwen"] = "Reads: Bailian Token Plan quota (needs a gateway usage endpoint) or the model catalog.",
        ["provider.reads.sensenova"] = "Reads: SenseNova Token Plan credit pool remaining (5h/7d).",
        ["provider.reads.http"] = "Reads: any status endpoint (status vocabulary / field mapping configured in the widget wizard).",
        ["provider.reads.default"] = "Reads: the data behind the connection.",
        ["provider.rec.empty"] = "Next: add a connection in the form below, then click \"Test\" on its row after saving.",
        ["provider.rec.failed"] = "Next: connection {0} failed its test — check credentials/endpoint, then click \"Test\" on its row to retry.",
        ["provider.rec.untested"] = "Next: click \"Test\" on a connection row to verify ({0}); once it passes you can quick-add a widget.",
        ["provider.rec.verifiedManual"] = "✓ Connection verified — add this source's widgets with the wizard below (they need required fields or there is no placement available right now).",
        ["provider.rec.quickAdd"] = "Quick-add \"{0}\" (connection {1} verified):",
        ["provider.rec.pinDesktop"] = "Pin to desktop",
        ["provider.rec.pinDesktopUnsupported"] = "Pin to desktop (this widget cannot be pinned)",
        ["provider.rec.island"] = "Add to the top island",
        ["provider.rec.islandUnavailable"] = "Add to the top island (the status bar is not set to island)",
        ["provider.rec.add"] = "Add {0}",
        ["provider.rec.savedIsland"] = "✓ Widget {0} added to the island, fetching now (data within seconds).",
        ["provider.rec.savedDesktop"] = "✓ Widget {0} pinned to the desktop, fetching now (data within seconds).",
        ["provider.rec.gotoPlacement"] = "Where it shows (component center)",
        ["provider.quick.noConnection"] = "✗ Add and test a Zhipu GLM connection (bigmodel type) above first.",
        ["provider.quick.saved"] = "✓ GLM quota widget {0} is on the desktop (connection {1}) — fetching now, data within seconds; if it stays blank check the logs in %APPDATA%\\Beacon\\logs.",
        ["provider.status.empty"] = "Not configured — fill in a connection below to enable.",
        ["provider.status.disabled"] = "disabled",
        ["provider.status.running"] = "running",
        ["provider.status.partial"] = "partially enabled ({0})",
        ["provider.status.summary"] = "{0} · {1} connections · {2} widgets",
        ["provider.empty.github"] = "No connection yet — enter a GitHub PAT (repo / workflow read scope).",
        ["provider.empty.jenkins"] = "No connection yet — enter the Jenkins base URL (e.g. https://jenkins.example.com). Anonymous-readable instances need no credentials; restricted instances take user:apiToken (Manage Jenkins → Users → API Token).",
        ["provider.empty.bigmodel"] = "No connection yet — enter a Zhipu API key (from the open.bigmodel.cn console; the monitoring endpoint is filled in by default, Z.AI users enter the international Endpoint).",
        ["provider.empty.ark"] = "No connection yet — create an AK/SK under \"API access keys\" in the Volcano console (ArkReadOnlyAccess is enough) and paste AccessKey:SecretKey into the Token box; ARK_API_KEY (inference) cannot read the quota endpoint (control-plane test returned 400).",
        ["provider.empty.claude"] = "No connection needed — reads local ~/.claude/projects session records directly; any name works (e.g. claude-local), Endpoint can be empty.",
        ["provider.empty.machine"] = "No connection needed — local data (resources/network/Git repositories), no credentials, no network; any name works (e.g. machine-local), leave Endpoint empty.",
        ["provider.empty.herald"] = "No connection yet — enter the Herald base URL (e.g. http://127.0.0.1:8080); when Herald runs with auth.enabled, enter an API key (config.yaml auth.api_keys), otherwise anonymous access works.",
        ["provider.empty.kimi"] = "No connection yet — enter a Kimi Code console key (sk-kimi-*, not interchangeable with the Moonshot open platform; the usage endpoint is filled in by default).",
        ["provider.empty.moonshot"] = "No connection yet — enter a Moonshot open platform key (platform.moonshot.cn → API Key management). It is a separate account system from the Kimi For Coding plan (keys are not interchangeable); the balance endpoint is filled in by default.",
        ["provider.empty.deepseek"] = "No connection yet — enter a DeepSeek open platform API key (platform.deepseek.com; the balance endpoint is filled in by default).",
        ["provider.empty.mimo"] = "No connection yet — enter a Xiaomi open platform API key (platform.xiaomimimo.com, verified on the inference domain). The official usage endpoint is not open (inference-domain /usage returned 404), so the card shows real model catalog data; once it opens, set usage_endpoint in the connection Settings.",
        ["provider.empty.codex"] = "No connection needed — reads local ~/.codex/sessions records directly; any name works (e.g. codex-local), Endpoint can be empty. The official usage endpoint needs ChatGPT OAuth (a different credential system), so the card shows local statistics.",
        ["provider.empty.copilot"] = "No connection yet — enter a GitHub PAT (create at github.com/settings/tokens with the copilot scope; the same quota endpoint as the official extension is filled in by default). The card reads plan quota (Pro 1500 premium requests/month, unlimited chat/completions) and the reset date; billing details are at github.com/settings/copilot.",
        ["provider.empty.opencode"] = "No connection yet — enter an OpenCode key (oc_sk, created under opencode.ai Console Keys; reading Budgets needs the All scope, an inference-only key cannot). The card reads official Console Budgets usage (this month's spend / monthly cap / reset date).",
        ["provider.empty.qwen"] = "No connection yet — enter a Bailian Token Plan key (created on the My subscriptions page at bailian.console.aliyun.com, sk-sp- prefix). The official quota REST endpoint is not open (the dedicated key only authorizes model calls), so the card shows the real model catalog; with a gateway/proxy usage endpoint, enter it under \"Usage endpoint\" below (GET + Bearer; a response containing percent/reset shows quota and reset date).",
        ["provider.empty.sensenova"] = "No connection yet — enter a SenseNova console session token (log in at platform.sensenova.cn, then F12 → Network → the Bearer part of any request's Authorization header; it is a session JWT, not an API key, and expires — the card tells you to re-take it). The credit pool endpoint is filled in by default. Multiple accounts = one connection per token.",
        ["provider.empty.default"] = "No connection yet — enter a LAN/internal endpoint (credentials optional); the status vocabulary / quota field mapping is configured in the widget wizard.",
        // —— 设置页导航壳（I18N-SETTINGS-1 批 3：窗口标题/左栏计数头/搜索框/分组头/读屏名/模块名与副标题）——
        ["settings.window.title"] = "Beacon Settings",
        ["nav.header.all"] = "Settings · {0} modules",
        ["nav.header.filtered"] = "Settings · {0}/{1} modules match \"{2}\"",
        ["nav.header.fieldHits"] = " · {0} settings",
        ["nav.search.placeholder"] = "Search settings (modules/fields), Enter to jump",
        ["nav.search.name"] = "Search settings (modules/fields)",
        ["nav.splitter.tooltip"] = "Drag to resize the left pane",
        ["nav.splitter.name"] = "Left pane width splitter",
        ["nav.icon.name"] = "{0} icon",
        ["nav.toggle.name"] = "Enable {0}",
        ["nav.group.sources"] = "Data sources",
        ["nav.group.advanced"] = "Backup & diagnostics",
        ["nav.module.general.name"] = "General",
        ["nav.module.general.subtitle"] = "Hotkey · Startup · Language · Frequency",
        ["nav.module.desktop.name"] = "Desktop display",
        ["nav.module.desktop.subtitle"] = "Status bar · Windows & board",
        ["nav.module.appearance.name"] = "Appearance",
        ["nav.module.appearance.subtitle"] = "Theme · Colors · Level colors · Motion",
        ["nav.module.components.name"] = "Component Center",
        ["nav.module.components.subtitle"] = "All widgets by type · Show/hide",
        ["nav.module.github.name"] = "GitHub",
        ["nav.module.github.subtitle"] = "Pull Requests · Actions",
        ["nav.module.jenkins.name"] = "Jenkins",
        ["nav.module.jenkins.subtitle"] = "Build status · Open-source standard API",
        ["nav.module.machine.name"] = "This PC",
        ["nav.module.machine.subtitle"] = "Local resources · Network · Git · No credentials",
        ["nav.module.herald.name"] = "Herald",
        ["nav.module.herald.subtitle"] = "Event ledger · Feeds · Delivery failures",
        ["nav.module.bigmodel.name"] = "Zhipu GLM",
        ["nav.module.bigmodel.subtitle"] = "Coding Plan quota",
        ["nav.module.ark.name"] = "Volcano Ark",
        ["nav.module.ark.subtitle"] = "Coding Plan Pro quota",
        ["nav.module.claude.name"] = "Claude Code",
        ["nav.module.claude.subtitle"] = "Local usage · No credentials",
        ["nav.module.kimi.name"] = "Kimi For Coding",
        ["nav.module.kimi.subtitle"] = "Plan balance · 5h/week",
        ["nav.module.moonshot.name"] = "Moonshot Platform",
        ["nav.module.moonshot.subtitle"] = "Platform balance · Not shared with Kimi",
        ["nav.module.deepseek.name"] = "DeepSeek",
        ["nav.module.deepseek.subtitle"] = "Platform balance",
        ["nav.module.mimo.name"] = "Xiaomi MiMo",
        ["nav.module.mimo.subtitle"] = "Model catalog · Usage pending official API",
        ["nav.module.codex.name"] = "OpenAI Codex",
        ["nav.module.codex.subtitle"] = "Local session stats · No credentials",
        ["nav.module.copilot.name"] = "GitHub Copilot",
        ["nav.module.copilot.subtitle"] = "Plan quota · Premium requests",
        ["nav.module.opencode.name"] = "OpenCode Go",
        ["nav.module.opencode.subtitle"] = "Console Budgets · Monthly usage",
        ["nav.module.qwen.name"] = "Alibaba Qwen",
        ["nav.module.qwen.subtitle"] = "Bailian Token Plan · Quota/reset",
        ["nav.module.sensenova.name"] = "SenseTime",
        ["nav.module.sensenova.subtitle"] = "Token Plan credits · 5h/7d",
        ["nav.module.http.name"] = "Custom HTTP",
        ["nav.module.http.subtitle"] = "Any status endpoint · Dot-path mapping",
        ["nav.module.actions.name"] = "Custom actions",
        ["nav.module.actions.subtitle"] = "HTTP · Webhook · Local commands",
        ["nav.module.advanced.name"] = "Advanced",
        ["nav.module.advanced.subtitle"] = "Diagnostics · Import/export · Notification rules",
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
        ["conn.type"] = "类型",
        ["conn.name"] = "名称（唯一 Id）",
        ["conn.usageEndpoint"] = "用量端点（可空 = 显示模型目录，官方额度口未开放）",
        ["conn.usageEndpointPlaceholder"] = "https://…/usage（GET + Bearer；响应含 percent/reset 即出额度卡）",
        ["conn.consoleCookie"] = "控制台 Cookie（可选，录了组件才显示套餐用量）",
        ["conn.consoleCookiePlaceholder"] = "浏览器 F12 → 应用 → Cookies → api-platform_ph 的值",
        ["conn.save"] = "保存连接",
        ["conn.cancelEdit"] = "取消编辑",
        ["conn.update"] = "更新连接",
        ["conn.savedKeepPlaceholder"] = "已保存（留空保持不变）",
        ["conn.err.noName"] = "✗ 请填写连接名称。",
        ["conn.err.exists"] = "✗ 连接 {0} 已存在。",
        ["conn.err.secretWrite"] = "✗ 密钥写入失败：{0}",
        ["conn.err.consoleWrite"] = "✗ 控制台 Cookie 写入失败：{0}",
        ["conn.saved"] = "✓ 连接 {0} 已保存。",
        ["conn.endpoint.default"] = "Endpoint（可空 = 官方 API）",
        ["conn.endpoint.bigmodel"] = "Endpoint（可空 = 官方监控接口；Z.AI 填国际站地址）",
        ["conn.endpoint.ark"] = "Endpoint（可空 = 官方网关 open.volcengineapi.com，一般不用改）",
        ["conn.endpoint.jenkins"] = "Endpoint（必填 = Jenkins 实例基址，如 https://jenkins.example.com）",
        ["conn.endpoint.claude"] = "会话目录（可空 = 默认 ~/.claude/projects）",
        ["conn.endpoint.machine"] = "无需 Endpoint（本机数据，留空）",
        ["conn.endpoint.herald"] = "Endpoint（必填 = Herald 基址，如 http://127.0.0.1:8080）",
        ["conn.endpoint.kimi"] = "Endpoint（可空 = 官方用量接口）",
        ["conn.endpoint.moonshot"] = "Endpoint（可空 = 官方余额接口 api.moonshot.cn/v1/users/me/balance）",
        ["conn.endpoint.deepseek"] = "Endpoint（可空 = 官方余额接口）",
        ["conn.endpoint.mimo"] = "Endpoint（可空 = 推理域 token-plan-cn.xiaomimimo.com/v1）",
        ["conn.endpoint.qwen"] = "Endpoint（可空 = 百炼兼容口 token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1）",
        ["conn.endpoint.sensenova"] = "Endpoint（可空 = 官方积分池接口）",
        ["conn.endpoint.codex"] = "会话目录（可空 = 默认 ~/.codex/sessions）",
        ["conn.endpoint.copilot"] = "Endpoint（可空 = 官方配额端点 copilot_internal/user）",
        ["conn.endpoint.opencode"] = "Endpoint（可空 = 官方 Console Budgets 接口）",
        ["conn.endpoint.http"] = "Endpoint（必填，如局域网打包工具地址）",
        ["conn.token.default"] = "Token（只写 DPAPI，JSON 仅存引用）",
        ["conn.token.github"] = "PAT（只写 DPAPI，JSON 仅存引用）",
        ["conn.token.jenkins"] = "user:apiToken（可空 = 匿名读；Manage Jenkins → Users → API Token 创建，只写 DPAPI）",
        ["conn.token.bigmodel"] = "API Key（只写 DPAPI；监控接口裸 Key 直传）",
        ["conn.token.ark"] = "AccessKey:SecretKey（冒号分隔一次粘贴，只进 DPAPI；控制台「API 访问密钥」创建）",
        ["conn.token.claude"] = "无需凭据（留空）",
        ["conn.token.machine"] = "无需凭据（留空）",
        ["conn.token.herald"] = "API Key（可空 = 匿名；Herald auth.enabled 开启时必填，只写 DPAPI）",
        ["conn.token.kimi"] = "API Key（sk-kimi-*，只写 DPAPI）",
        ["conn.token.moonshot"] = "API Key（开放平台 Key，只写 DPAPI；Bearer 直传）",
        ["conn.token.deepseek"] = "API Key（只写 DPAPI）",
        ["conn.token.mimo"] = "API Key（只写 DPAPI；Bearer 直传）",
        ["conn.token.qwen"] = "API Key（sk-sp- 专属 Key，只写 DPAPI；Bearer 直传）",
        ["conn.token.sensenova"] = "控制台 JWT（会话令牌，非 API Key；只写 DPAPI；过期卡面提示重取）",
        ["conn.token.codex"] = "无需凭据（留空）",
        ["conn.token.copilot"] = "PAT（需 copilot scope，只写 DPAPI）",
        ["conn.token.opencode"] = "API Key（oc_sk，只写 DPAPI；读 Budgets 需 All 权限）",
        ["conn.token.http"] = "API Key（可选，只写 DPAPI；默认 Bearer 头，可在 config.json 改）",
        ["conn.empty"] = "尚无连接。",
        ["conn.row.noCredential"] = " · 无凭据",
        ["conn.row.credentialSaved"] = " · 凭据已存",
        ["conn.row.disabled"] = " · 已停用",
        ["conn.row.toggleName"] = "{0} 启用",
        ["conn.test"] = "测试",
        ["conn.edit"] = "编辑",
        ["conn.state.ok"] = "✓ 测试通过",
        ["conn.state.degraded"] = "△ 降级{0}",
        ["conn.state.failed"] = "✗ 测试失败{0}",
        ["conn.state.saved"] = "已保存 · 待验证",
        ["conn.detailSep"] = "：",
        ["conn.test.noProvider"] = "✗ 连接类型 {0} 无 Provider。",
        ["conn.test.ok"] = "✓ {0} 连接正常——在下方组件向导选该连接，或用「一键添加」即可上板。",
        ["conn.test.degraded"] = "△ {0} 降级{1}——仍可添加组件上板。",
        ["conn.test.offline"] = "✗ {0} 不可达{1}。",
        ["conn.test.unauthorized"] = "✗ {0} 认证失败{1}，检查 token。",
        ["conn.test.unknown"] = "✗ {0} 状态未知{1}。",
        ["conn.test.failed"] = "✗ 测试失败：{0}",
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
        // —— 组件向导（步骤②）/ 组件行 / 通知规则（设置页存量硬编码迁移批 1）——
        ["widget.type"] = "类型",
        ["widget.connection"] = "连接",
        ["widget.tier"] = "刷新档",
        ["widget.tier.pr"] = "pr · 60 秒（PR 轮询）",
        ["widget.tier.ci"] = "ci · 15 秒（CI 检查）",
        ["widget.tier.machine"] = "machine · 15 秒（机器状态）",
        ["widget.tier.agent"] = "agent · 10 秒（Agent 会话）",
        ["widget.tier.workflow"] = "workflow · 10 秒（工作流）",
        ["widget.tier.static"] = "static · 手动刷新",
        ["widget.tier.default"] = "default · 60 秒（通用默认）",
        ["widget.interval"] = "此组件刷新频率（不选=按继承）",
        ["widget.interval.inherit"] = "跟随刷新档",
        ["widget.interval.30"] = "30 秒",
        ["widget.interval.60"] = "1 分钟",
        ["widget.interval.120"] = "2 分钟",
        ["widget.interval.300"] = "5 分钟",
        ["widget.interval.900"] = "15 分钟",
        ["widget.interval.3600"] = "1 小时",
        ["widget.color"] = "颜色覆盖（可选 #RRGGBB，作用于状态灯）",
        ["widget.pin"] = "添加到桌面（钉选）",
        ["widget.add"] = "添加组件",
        ["widget.inheritHint"] = "刷新继承：此组件刷新频率 > 全局默认刷新间隔（常规页） > 刷新档；「手动刷新」档只在你点刷新时拉取。拉取连续失败时运行期会指数退避重试，恢复后回到配置节拍——退避不是配置频率。",
        ["widget.fieldDefault"] = "默认",
        ["widget.fieldRequired"] = "（必填）",
        ["widget.err.noType"] = "✗ 请选择组件类型。",
        ["widget.err.noConnection"] = "✗ 请先添加一个连接。",
        ["widget.err.fieldRequired"] = "✗ {0} 为必填。",
        ["widget.err.color"] = "✗ 颜色覆盖格式无效（#RRGGBB 或 #AARRGGBB）。",
        ["widget.savedPinned"] = "✓ 组件 {0} 已添加并钉到桌面，正在拉取（几秒内出数）。",
        ["widget.savedUnpinned"] = "✓ 组件 {0} 已添加（未钉选，可在上方组件行开启「钉」上板）。",
        ["widget.empty"] = "尚无组件——用下方向导添加，字段由组件类型决定。",
        ["widget.row.pinned"] = " · 已钉",
        ["widget.row.colorOverride"] = " · 覆盖 {0}",
        ["widget.row.missingConnection"] = " · 连接缺失",
        ["widget.row.pin"] = "钉",
        ["widget.tree"] = "组件树",
        ["widget.style"] = "展示样式",
        ["widget.instanceHeader"] = "组件实例面（点组件行「组件树」载入）",
        ["widget.instanceHeaderFor"] = "组件实例面 · {0}",
        ["rules.none"] = "（无规则）",
        ["rules.sound"] = " · 声音",
        ["rules.cooldown"] = " · 冷却 {0:F0}min",
        ["rules.perThreshold"] = " · 每阈值一次",
        ["common.listSep"] = "、",
        // —— Provider 页（三步向导所在页：能力句/空态句/推荐区/页头状态）——
        ["provider.actions"] = "自定义动作",
        ["provider.diagnose"] = "诊断",
        ["provider.diagnoseHint"] = "逐跳诊断日志：%APPDATA%\\Beacon\\logs\\beacon-*.log（每跳一行：一键添加→拉取→字段映射→渲染；组件不出数先看这里最新一份）。",
        ["provider.importExport"] = "导入导出",
        ["provider.notificationRules"] = "通知规则",
        ["provider.rulesHint"] = "规则经 config.json 的 notificationRules 自定义；留空使用内置默认。",
        ["provider.quickGlm"] = "一键添加 GLM 额度组件（示例）",
        ["provider.treeExpander"] = "组件树（高级 · 声明式编辑）",
        ["provider.reads.github"] = "能读到：Pull Requests 列表与检查状态、Actions 运行记录。",
        ["provider.reads.jenkins"] = "能读到：Jenkins 任务最近构建状态与进度。",
        ["provider.reads.machine"] = "能读到：本机 CPU/内存/网络、Git 仓库状态（零凭据零网络）。",
        ["provider.reads.herald"] = "能读到：Herald 事件台账、订阅源健康与投递失败。",
        ["provider.reads.bigmodel"] = "能读到：GLM Coding Plan 额度余量与 5h/周/月重置窗口。",
        ["provider.reads.ark"] = "能读到：火山方舟 Coding Plan Pro 额度余量。",
        ["provider.reads.claude"] = "能读到：本机 Claude Code 会话统计（零凭据）。",
        ["provider.reads.kimi"] = "能读到：Kimi For Coding 套餐余量（5h/周窗口）。",
        ["provider.reads.moonshot"] = "能读到：Moonshot 开放平台余额。",
        ["provider.reads.deepseek"] = "能读到：DeepSeek 开放平台余额。",
        ["provider.reads.mimo"] = "能读到：小米 MiMo 模型目录（官方用量口未开放）。",
        ["provider.reads.codex"] = "能读到：本机 OpenAI Codex 会话统计（零凭据）。",
        ["provider.reads.copilot"] = "能读到：Copilot 套餐配额与高级请求用量。",
        ["provider.reads.opencode"] = "能读到：OpenCode Console Budgets 月度用量。",
        ["provider.reads.qwen"] = "能读到：百炼 Token Plan 额度（需网关用量口）或模型目录。",
        ["provider.reads.sensenova"] = "能读到：商汤 Token Plan 积分池余量（5h/7d）。",
        ["provider.reads.http"] = "能读到：任意状态接口（状态词表/字段映射在组件向导里配）。",
        ["provider.reads.default"] = "能读到：连接对应的数据。",
        ["provider.rec.empty"] = "下一步：在下方表单添加连接，保存后点行内「测试」验证。",
        ["provider.rec.failed"] = "下一步：连接 {0} 测试未通过——检查凭据/端点后点行内「测试」重试。",
        ["provider.rec.untested"] = "下一步：点连接行「测试」验证（{0}），通过后可直接快速添加组件。",
        ["provider.rec.verifiedManual"] = "✓ 连接已验证——该来源的组件用下方组件向导添加（需必填字段或当前无可放位置）。",
        ["provider.rec.quickAdd"] = "快速添加「{0}」（连接 {1} 已验证）：",
        ["provider.rec.pinDesktop"] = "钉到桌面",
        ["provider.rec.pinDesktopUnsupported"] = "钉到桌面（该组件不支持钉选）",
        ["provider.rec.island"] = "加入顶部悬浮岛",
        ["provider.rec.islandUnavailable"] = "加入顶部悬浮岛（状态条当前未选悬浮岛）",
        ["provider.rec.add"] = "添加 {0}",
        ["provider.rec.savedIsland"] = "✓ 组件 {0} 已加入悬浮岛，正在拉取（几秒内出数）。",
        ["provider.rec.savedDesktop"] = "✓ 组件 {0} 已钉到桌面，正在拉取（几秒内出数）。",
        ["provider.rec.gotoPlacement"] = "查看去向（组件中心）",
        ["provider.quick.noConnection"] = "✗ 先在上方添加并测试一个智谱 GLM 连接（bigmodel 类型）。",
        ["provider.quick.saved"] = "✓ GLM 额度组件 {0} 已上板（连接 {1}）——正在拉取，几秒内出数；若持续空白看日志 %APPDATA%\\Beacon\\logs。",
        ["provider.status.empty"] = "未配置——填下方连接后即启用。",
        ["provider.status.disabled"] = "已停用",
        ["provider.status.running"] = "运行中",
        ["provider.status.partial"] = "部分启用（{0}）",
        ["provider.status.summary"] = "{0} · {1} 连接 · {2} 组件",
        ["provider.empty.github"] = "尚无连接——填一个 GitHub PAT（需要 repo / workflow 读权限）。",
        ["provider.empty.jenkins"] = "尚无连接——填 Jenkins 实例基址（如 https://jenkins.example.com）。匿名可读实例免凭据；受限实例填 user:apiToken（Manage Jenkins → Users → API Token）。",
        ["provider.empty.bigmodel"] = "尚无连接——填智谱 API Key（open.bigmodel.cn 控制台获取，监控接口自动带默认端点；Z.AI 填国际站 Endpoint）。",
        ["provider.empty.ark"] = "尚无连接——火山控制台「API 访问密钥」创建 AK/SK（ArkReadOnlyAccess 权限即可），Token 框一次粘贴 AccessKey:SecretKey；推理用 ARK_API_KEY 调不了额度口（管控面实测 400 拒绝）。",
        ["provider.empty.claude"] = "无需连接配置——直接读本机 ~/.claude/projects 会话记录；名称随意填（如 claude-local），Endpoint 可空。",
        ["provider.empty.machine"] = "无需连接配置——本机数据（资源/网络/Git 仓库），零凭据零网络；名称随意填（如 machine-local），Endpoint 留空。",
        ["provider.empty.herald"] = "尚无连接——填 Herald 基址（如 http://127.0.0.1:8080）；Herald 开启 auth.enabled 时录 API Key（config.yaml auth.api_keys），未开 auth 匿名可用。",
        ["provider.empty.kimi"] = "尚无连接——填 Kimi Code 控制台 Key（sk-kimi-*，与 Moonshot 开放平台不通用；用量接口自动带默认端点）。",
        ["provider.empty.moonshot"] = "尚无连接——填 Moonshot 开放平台 Key（platform.moonshot.cn → API Key 管理）。与 Kimi For Coding 套餐是两套账号体系（Key 不通用）；余额接口自动带默认端点。",
        ["provider.empty.deepseek"] = "尚无连接——填 DeepSeek 开放平台 API Key（platform.deepseek.com；余额接口自动带默认端点）。",
        ["provider.empty.mimo"] = "尚无连接——填小米开放平台 API Key（platform.xiaomimimo.com，实测推理域可用）。官方未开放用量接口（推理域 /usage 实测 404），卡片显示模型目录真数据；日后开放可在连接 Settings 填 usage_endpoint。",
        ["provider.empty.codex"] = "无需连接配置——直接读本机 ~/.codex/sessions 会话记录；名称随意填（如 codex-local），Endpoint 可空。官方用量口需 ChatGPT OAuth（不同凭据体系），卡片为本地统计口径。",
        ["provider.empty.copilot"] = "尚无连接——填 GitHub PAT（github.com/settings/tokens 创建并勾选 copilot scope，官方扩展同款配额端点自动带默认地址）。卡片直读套餐配额（Pro 1500 高级请求/月、聊天/补全无限）与额度重置日；续费信息在 github.com/settings/copilot 查看。",
        ["provider.empty.opencode"] = "尚无连接——填 OpenCode Key（oc_sk，opencode.ai Console Keys 创建；读 Budgets 需 All 权限，inference-only Key 读不了）。卡片直读官方 Console Budgets 用量（本月消费/月度上限/重置日）。",
        ["provider.empty.qwen"] = "尚无连接——填百炼 Token Plan 专属 Key（bailian.console.aliyun.com 我的订阅页创建，sk-sp- 前缀）。官方额度查询 REST 口未开放（专属 Key 实测只授权模型调用），卡片默认显示模型目录真数据；有网关/代理用量口可在下方「用量端点」填入（GET + Bearer，响应含 percent/reset 即出额度+重置日）。",
        ["provider.empty.sensenova"] = "尚无连接——填商汤控制台会话令牌（platform.sensenova.cn 登录后 F12 → 网络任一请求的 Authorization 头 Bearer 后段，是会话 JWT 不是 API Key；有有效期，过期卡面会提示重取）。积分池额度接口自动带默认端点。多账号 = 建多条连接各填一个令牌。",
        ["provider.empty.default"] = "尚无连接——填局域网/内部接口地址（可空凭据）；状态词表/额度字段映射在组件向导里配。",
        // —— 设置页导航壳（I18N-SETTINGS-1 批 3：窗口标题/左栏计数头/搜索框/分组头/读屏名/模块名与副标题）——
        ["settings.window.title"] = "Beacon 设置",
        ["nav.header.all"] = "配置中心 · {0} 个模块",
        ["nav.header.filtered"] = "配置中心 · {0}/{1} 个模块匹配「{2}」",
        ["nav.header.fieldHits"] = " · {0} 设置项",
        ["nav.search.placeholder"] = "搜索设置（模块/字段），回车跳转",
        ["nav.search.name"] = "搜索设置（模块/字段）",
        ["nav.splitter.tooltip"] = "拖拽调整左栏宽度",
        ["nav.splitter.name"] = "左栏宽度分隔条",
        ["nav.icon.name"] = "{0} 图标",
        ["nav.toggle.name"] = "{0} 启用",
        ["nav.group.sources"] = "数据来源",
        ["nav.group.advanced"] = "备份与诊断",
        ["nav.module.general.name"] = "常规",
        ["nav.module.general.subtitle"] = "热键 · 自启 · 语言 · 频率",
        ["nav.module.desktop.name"] = "桌面显示",
        ["nav.module.desktop.subtitle"] = "状态条 · 窗口与看板",
        ["nav.module.appearance.name"] = "外观",
        ["nav.module.appearance.subtitle"] = "主题 · 配色 · 级别色 · 动效",
        ["nav.module.components.name"] = "组件中心",
        ["nav.module.components.subtitle"] = "全部组件按类型分组 · 勾选显隐",
        ["nav.module.github.name"] = "GitHub",
        ["nav.module.github.subtitle"] = "Pull Requests · Actions",
        ["nav.module.jenkins.name"] = "Jenkins",
        ["nav.module.jenkins.subtitle"] = "构建状态 · 开源标准 API",
        ["nav.module.machine.name"] = "本机",
        ["nav.module.machine.subtitle"] = "本机资源 · 网络 · Git · 零凭据",
        ["nav.module.herald.name"] = "Herald",
        ["nav.module.herald.subtitle"] = "事件台账 · 订阅源 · 投递失败",
        ["nav.module.bigmodel.name"] = "智谱 GLM",
        ["nav.module.bigmodel.subtitle"] = "Coding Plan 额度",
        ["nav.module.ark.name"] = "火山方舟",
        ["nav.module.ark.subtitle"] = "Coding Plan Pro 额度",
        ["nav.module.claude.name"] = "Claude Code",
        ["nav.module.claude.subtitle"] = "本机用量 · 零凭据",
        ["nav.module.kimi.name"] = "Kimi For Coding",
        ["nav.module.kimi.subtitle"] = "套餐余量 · 5h/周",
        ["nav.module.moonshot.name"] = "Moonshot 开放平台",
        ["nav.module.moonshot.subtitle"] = "开放平台余额 · 与 Kimi 不通用",
        ["nav.module.deepseek.name"] = "DeepSeek",
        ["nav.module.deepseek.subtitle"] = "开放平台余额",
        ["nav.module.mimo.name"] = "小米 MiMo",
        ["nav.module.mimo.subtitle"] = "模型目录 · 用量待官方开放",
        ["nav.module.codex.name"] = "OpenAI Codex",
        ["nav.module.codex.subtitle"] = "本机会话统计 · 零凭据",
        ["nav.module.copilot.name"] = "GitHub Copilot",
        ["nav.module.copilot.subtitle"] = "套餐配额 · 高级请求",
        ["nav.module.opencode.name"] = "OpenCode Go",
        ["nav.module.opencode.subtitle"] = "Console Budgets · 月度用量",
        ["nav.module.qwen.name"] = "阿里千问",
        ["nav.module.qwen.subtitle"] = "百炼 Token Plan · 额度/重置",
        ["nav.module.sensenova.name"] = "商汤",
        ["nav.module.sensenova.subtitle"] = "Token Plan 积分池 · 5h/7d",
        ["nav.module.http.name"] = "自定义 HTTP",
        ["nav.module.http.subtitle"] = "任意状态接口 · 点路径映射",
        ["nav.module.actions.name"] = "自定义动作",
        ["nav.module.actions.subtitle"] = "HTTP · Webhook · 本机命令",
        ["nav.module.advanced.name"] = "高级",
        ["nav.module.advanced.subtitle"] = "诊断 · 导入导出 · 通知规则",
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

    // —— 连接编辑器 / 连接行 / 状态 chip / 测试反馈（设置页存量硬编码迁移批 2）——
    public static string ConnType => Get("conn.type");
    public static string ConnName => Get("conn.name");
    public static string ConnUsageEndpoint => Get("conn.usageEndpoint");
    public static string ConnUsageEndpointPlaceholder => Get("conn.usageEndpointPlaceholder");
    public static string ConnConsoleCookie => Get("conn.consoleCookie");
    public static string ConnConsoleCookiePlaceholder => Get("conn.consoleCookiePlaceholder");
    public static string ConnSave => Get("conn.save");
    public static string ConnCancelEdit => Get("conn.cancelEdit");
    public static string ConnUpdate => Get("conn.update");
    public static string ConnSavedKeepPlaceholder => Get("conn.savedKeepPlaceholder");
    public static string ConnErrNoName => Get("conn.err.noName");
    public static string ConnErrExists(string id) => Format("conn.err.exists", id);
    public static string ConnErrSecretWrite(string message) => Format("conn.err.secretWrite", message);
    public static string ConnErrConsoleWrite(string message) => Format("conn.err.consoleWrite", message);
    public static string ConnSaved(string id) => Format("conn.saved", id);
    /// <summary>Endpoint 框头（conn.endpoint.{type}）；未登记类型退 default（不露键名）。</summary>
    public static string ConnEndpointHeaderText(string? type)
        => Get($"conn.endpoint.{type}") is { } text && !text.StartsWith("conn.endpoint.", StringComparison.Ordinal) ? text : Get("conn.endpoint.default");
    /// <summary>Token 框头（conn.token.{type}）；未登记类型退 default（不露键名）。</summary>
    public static string ConnTokenHeaderText(string? type)
        => Get($"conn.token.{type}") is { } text && !text.StartsWith("conn.token.", StringComparison.Ordinal) ? text : Get("conn.token.default");
    public static string ConnEmpty => Get("conn.empty");
    public static string ConnRowNoCredential => Get("conn.row.noCredential");
    public static string ConnRowCredentialSaved => Get("conn.row.credentialSaved");
    public static string ConnRowDisabled => Get("conn.row.disabled");
    public static string ConnRowToggleName(string id) => Format("conn.row.toggleName", id);
    public static string ConnTest => Get("conn.test");
    public static string ConnEdit => Get("conn.edit");
    public static string ConnStateOk => Get("conn.state.ok");
    public static string ConnStateDegraded(string detail) => Format("conn.state.degraded", detail);
    public static string ConnStateFailed(string detail) => Format("conn.state.failed", detail);
    public static string ConnStateSaved => Get("conn.state.saved");
    /// <summary>测试明细与结论之间的分隔（中英冒号不同）。</summary>
    public static string ConnDetailSep => Get("conn.detailSep");
    public static string ConnTestNoProvider(string type) => Format("conn.test.noProvider", type);
    public static string ConnTestOk(string id) => Format("conn.test.ok", id);
    public static string ConnTestDegraded(string id, string detail) => Format("conn.test.degraded", id, detail);
    public static string ConnTestOffline(string id, string detail) => Format("conn.test.offline", id, detail);
    public static string ConnTestUnauthorized(string id, string detail) => Format("conn.test.unauthorized", id, detail);
    public static string ConnTestUnknown(string id, string detail) => Format("conn.test.unknown", id, detail);
    public static string ConnTestFailed(string message) => Format("conn.test.failed", message);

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

    // —— 组件向导（步骤②）/ 组件行 / 通知规则 / Provider 页（设置页存量硬编码迁移批 1）——
    public static string WidgetType => Get("widget.type");
    public static string WidgetConnection => Get("widget.connection");
    public static string WidgetTier => Get("widget.tier");
    public static string WidgetTierLabel(string tier) => Get($"widget.tier.{tier}");
    public static string WidgetInterval => Get("widget.interval");
    public static string WidgetIntervalInherit => Get("widget.interval.inherit");
    public static string WidgetIntervalLabel(string seconds) => Get($"widget.interval.{seconds}");
    public static string WidgetColor => Get("widget.color");
    public static string WidgetPin => Get("widget.pin");
    public static string WidgetAdd => Get("widget.add");
    public static string WidgetInheritHint => Get("widget.inheritHint");
    public static string WidgetFieldDefault => Get("widget.fieldDefault");
    public static string WidgetFieldRequired => Get("widget.fieldRequired");
    public static string WidgetErrNoType => Get("widget.err.noType");
    public static string WidgetErrNoConnection => Get("widget.err.noConnection");
    public static string WidgetErrFieldRequired(string field) => Format("widget.err.fieldRequired", field);
    public static string WidgetErrColor => Get("widget.err.color");
    public static string WidgetSavedPinned(string id) => Format("widget.savedPinned", id);
    public static string WidgetSavedUnpinned(string id) => Format("widget.savedUnpinned", id);
    public static string WidgetEmpty => Get("widget.empty");
    public static string WidgetRowPinned => Get("widget.row.pinned");
    public static string WidgetRowColorOverride(string color) => Format("widget.row.colorOverride", color);
    public static string WidgetRowMissingConnection => Get("widget.row.missingConnection");
    public static string WidgetRowPin => Get("widget.row.pin");
    public static string WidgetTree => Get("widget.tree");
    public static string WidgetStyle => Get("widget.style");
    public static string WidgetInstanceHeader => Get("widget.instanceHeader");
    public static string WidgetInstanceHeaderFor(string id) => Format("widget.instanceHeaderFor", id);
    public static string RulesNone => Get("rules.none");
    public static string RulesSound => Get("rules.sound");
    public static string RulesCooldown(double minutes) => Format("rules.cooldown", minutes);
    public static string RulesPerThreshold => Get("rules.perThreshold");
    public static string CommonListSep => Get("common.listSep");
    public static string ProviderActions => Get("provider.actions");
    public static string ProviderDiagnose => Get("provider.diagnose");
    public static string ProviderDiagnoseHint => Get("provider.diagnoseHint");
    public static string ProviderImportExport => Get("provider.importExport");
    public static string ProviderNotificationRules => Get("provider.notificationRules");
    public static string ProviderRulesHint => Get("provider.rulesHint");
    public static string ProviderQuickGlm => Get("provider.quickGlm");
    public static string ProviderTreeExpander => Get("provider.treeExpander");
    /// <summary>页头能力句（provider.reads.{type}）；未登记类型退 default 句（不露键名）。</summary>
    public static string ProviderReadsText(string type)
        => Get($"provider.reads.{type}") is { } text && !text.StartsWith("provider.reads.", StringComparison.Ordinal) ? text : Get("provider.reads.default");
    public static string ProviderRecEmpty => Get("provider.rec.empty");
    public static string ProviderRecFailed(string ids) => Format("provider.rec.failed", ids);
    public static string ProviderRecUntested(string ids) => Format("provider.rec.untested", ids);
    public static string ProviderRecVerifiedManual => Get("provider.rec.verifiedManual");
    public static string ProviderRecQuickAdd(string name, string connection) => Format("provider.rec.quickAdd", name, connection);
    public static string ProviderRecPinDesktop => Get("provider.rec.pinDesktop");
    public static string ProviderRecPinDesktopUnsupported => Get("provider.rec.pinDesktopUnsupported");
    public static string ProviderRecIsland => Get("provider.rec.island");
    public static string ProviderRecIslandUnavailable => Get("provider.rec.islandUnavailable");
    public static string ProviderRecAdd(string name) => Format("provider.rec.add", name);
    public static string ProviderRecSavedIsland(string id) => Format("provider.rec.savedIsland", id);
    public static string ProviderRecSavedDesktop(string id) => Format("provider.rec.savedDesktop", id);
    public static string ProviderRecGotoPlacement => Get("provider.rec.gotoPlacement");
    public static string ProviderQuickNoConnection => Get("provider.quick.noConnection");
    public static string ProviderQuickSaved(string id, string connection) => Format("provider.quick.saved", id, connection);
    public static string ProviderStatusEmpty => Get("provider.status.empty");
    public static string ProviderStatusDisabled => Get("provider.status.disabled");
    public static string ProviderStatusRunning => Get("provider.status.running");
    public static string ProviderStatusPartial(string fraction) => Format("provider.status.partial", fraction);
    public static string ProviderStatusSummary(string state, int connections, int widgets) => Format("provider.status.summary", state, connections, widgets);
    /// <summary>空态句（provider.empty.{type}）；未登记类型退 default 句（不露键名）。</summary>
    public static string ProviderEmptyHintText(string type)
        => Get($"provider.empty.{type}") is { } text && !text.StartsWith("provider.empty.", StringComparison.Ordinal) ? text : Get("provider.empty.default");

    // —— 设置页导航壳（I18N-SETTINGS-1 批 3：窗口标题/左栏计数头/搜索框/分组头/读屏名/模块名与副标题）——
    public static string SettingsWindowTitle => Get("settings.window.title");
    public static string NavHeaderAll(int count) => Format("nav.header.all", count);
    public static string NavHeaderFiltered(int hits, int total, string query) => Format("nav.header.filtered", hits, total, query);
    public static string NavHeaderFieldHits(int count) => Format("nav.header.fieldHits", count);
    public static string NavSearchPlaceholder => Get("nav.search.placeholder");
    public static string NavSearchName => Get("nav.search.name");
    public static string NavSplitterTooltip => Get("nav.splitter.tooltip");
    public static string NavSplitterName => Get("nav.splitter.name");
    public static string NavIconName(string module) => Format("nav.icon.name", module);
    public static string NavToggleName(string module) => Format("nav.toggle.name", module);
    public static string NavGroupSources => Get("nav.group.sources");
    public static string NavGroupAdvanced => Get("nav.group.advanced");
    /// <summary>左栏模块名（nav.module.{key}.name）；未登记键退键名本身（不露键名）。</summary>
    public static string NavModuleName(string key)
        => Get($"nav.module.{key}.name") is { } text && !text.StartsWith("nav.module.", StringComparison.Ordinal) ? text : key;
    /// <summary>左栏模块副标题（nav.module.{key}.subtitle）；未登记键退空串。</summary>
    public static string NavModuleSubtitle(string key)
        => Get($"nav.module.{key}.subtitle") is { } text && !text.StartsWith("nav.module.", StringComparison.Ordinal) ? text : "";
    private static string Format(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, Get(key), args);
}
