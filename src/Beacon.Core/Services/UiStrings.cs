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
        // —— I18N-SETTINGS-1 批 4：设置页正文（常规/桌面显示/外观/组件中心/组件树/导入导出）+ Core 刷新/去向/目录词 ——
        ["page.general.title"] = "General",
        ["page.general.hotkeyHeader"] = "Global hotkey (e.g. Ctrl+Alt+B)",
        ["page.general.hotkeyHint"] = "The global hotkey applies immediately (re-registered on change); if it is taken or invalid, the previous hotkey is kept and the reason appears on the next line.",
        ["page.general.startupHeader"] = "Launch at startup",
        ["page.general.startupHint"] = "Written to the current user's Run registry key (applies immediately on save); Windows launches it with explorer at next sign-in.",
        ["page.general.themePointerHint"] = "The theme is chosen on the Appearance page: card picker, applies immediately (follow system / light / dark).",
        ["page.general.languageHint"] = "Language applies immediately to the board, tray and settings window (component display names follow their configured labels).",
        ["page.general.pollHeader"] = "Default refresh interval (components without their own rate)",
        ["page.general.pollHint"] = "The default refresh interval rebuilds the scheduler immediately; it only affects components without their own refresh rate — component overrides win (set \"this component's refresh rate\" in the component wizard).",
        ["page.general.desktopPointerHint"] = "Status bar (off / bottom-right capsule / top floating island), window layout, board access, opacity and edge collapse live on the Desktop display page (immediate); component visibility and island onboarding live in Component Center.",
        ["page.hotkey.ok"] = "✓ Hotkey {0} is active (registered immediately).",
        ["page.hotkey.failed"] = "✗ Hotkey {0} failed to register (taken by another program or invalid); the previous hotkey {1} is still active — change it in the box above and try again.",
        ["poll.preset.default"] = "Per component tier (default)",
        ["poll.custom.minutes"] = "Custom · {0} min",
        ["poll.custom.seconds"] = "Custom · {0} s",
        ["poll.custom.mixed"] = "Custom · {0} min {1} s",
        ["period.minutes"] = "{0} min",
        ["period.seconds"] = "{0} s",
        ["period.mixed"] = "{0} min {1} s",
        ["refresh.describe.manual"] = "Manual refresh · no automatic polling",
        ["refresh.describe.component"] = "Every {0} · this component's refresh rate",
        ["refresh.describe.global"] = "Every {0} · default refresh interval",
        ["refresh.describe.tier"] = "Every {0} · tier {1}",
        ["placement.label.shown"] = "Shown",
        ["placement.label.unpinned"] = "Not pinned",
        ["placement.label.unsupported"] = "Pin unsupported",
        ["placement.label.globalhidden"] = "Hidden",
        ["placement.label.sourcedisabled"] = "Source disabled",
        ["placement.label.numericsuppressed"] = "Numbers off",
        ["placement.label.unknown"] = "Unknown",
        ["placement.label.onboarded"] = "On island",
        ["placement.label.notonboarded"] = "Not on island",
        ["placement.label.islandoff"] = "Island off",
        ["placement.label.islandhidden"] = "Hidden",
        ["placement.label.overflows"] = "Collapsed row overflow",
        ["placement.note.unsupported"] = "This type does not support pinning",
        ["placement.note.globalhidden"] = "Hidden (also excluded from status aggregation)",
        ["placement.note.sourcedisabled"] = "Source is disabled",
        ["placement.note.numericsuppressed"] = "\"Show numbers & quotas on desktop\" is off",
        ["placement.note.unpinned"] = "Not pinned to desktop",
        ["placement.note.shown.floating"] = "Shown (own window)",
        ["placement.note.shown.panel"] = "Shown (shared panel)",
        ["placement.note.islandoff"] = "Floating island is not enabled",
        ["placement.note.islandhidden"] = "Hidden (not rendered on the island)",
        ["placement.note.notonboarded"] = "Not added to the island",
        ["placement.note.overflows"] = "Island slot {0} does not fit the collapsed row (reachable in carousel mode)",
        ["placement.note.onboarded"] = "On island · slot {0}",
        ["catalog.category.status"] = "Status monitoring",
        ["catalog.category.machine"] = "This PC",
        ["catalog.category.events"] = "Events & subscriptions",
        ["catalog.category.quota"] = "Quota & usage",
        ["catalog.category.other"] = "Other",
        ["catalog.category.island"] = "Floating island",
        ["catalog.island.ring"] = "Progress ring",
        ["catalog.island.bar"] = "Progress bar",
        ["page.center.title"] = "Component Center",
        ["page.center.hint"] = "All displayable components grouped by type: check = show on the floating panel, uncheck = hide (immediate, kept across restarts). Pin and layout data are untouched; re-check to restore.",
        ["page.center.carrierTitle"] = "Display carriers",
        ["page.center.carrierHint"] = "Carrier entry points are unified on the Desktop display page: status bar (off / bottom-right capsule / top floating island) + windows & board (desktop component layout / show numbers & quotas on desktop / allow board / opacity / edge collapse), all immediate.",
        ["page.center.emptyHint"] = "No components yet — create a connection and components from a module page on the left, then come back here to manage visibility.",
        ["page.center.col.component"] = "Component",
        ["page.center.col.desktop"] = "Desktop",
        ["page.center.col.island"] = "Floating island",
        ["page.center.col.settings"] = "Settings",
        ["page.center.groupCount"] = "{0} ({1})",
        ["page.center.noSource"] = "No source connected",
        ["page.center.editStyle"] = "Edit style",
        ["page.center.joinIsland"] = "Add to floating island",
        ["page.center.openSource"] = "Open data source",
        ["page.center.hiddenSuffix"] = " · hidden",
        ["page.island.offHint"] = "The floating island is not enabled (Desktop display → status bar: choose \"Top floating island\" to configure collapsed-state content; the settings below are collapsed, lists and order are kept as-is).",
        ["page.island.modeHeader"] = "Island collapsed-state display",
        ["page.island.mode.single"] = "Single resident",
        ["page.island.mode.stack"] = "Stacked",
        ["page.island.mode.carousel"] = "Badge + carousel",
        ["page.island.onboardHint"] = "Real components on the island: check = rendered in the collapsed state in check order (virtual ring/bar first, then this list order); uncheck = not on the island. Components unchecked in Component Center are not rendered even when on the island (gone from every carrier).",
        ["page.about.version"] = "Beacon version: {0}",
        ["page.about.openDownload"] = "Open download page",
        ["page.about.checkUpdate"] = "Check for updates",
        ["page.about.checking"] = "Checking…",
        ["page.about.homepage"] = "Project home",
        ["page.about.hint"] = "Update checks use GitHub Releases: only stable releases are compared (nightly pre-releases are excluded; daily-build date versions always count as up to date). An automatic check runs about 20 seconds after startup and is cached; results are informational only, nothing is auto-installed. To upgrade, download and install over the current copy, then Exit from the tray and restart (single instance, resident).",
        ["page.about.remoteNone"] = "Latest remote version: — (not checked)",
        ["page.about.verdictNone"] = "Check result: not checked (an automatic check runs about 20 seconds after startup; you can also check manually)",
        ["page.about.checkedNone"] = "Last check: —",
        ["page.about.remote"] = "Latest remote version: {0}",
        ["page.about.checkedAt"] = "Last check: {0}",
        ["page.about.verdict.networkFailure"] = "Check result: could not check for updates ({0})",
        ["page.about.verdict.upToDate"] = "Check result: up to date",
        ["page.about.verdict.updateAvailable"] = "Check result: new version {0} available",
        ["page.about.verdict.incomparable"] = "Check result: could not compare version numbers",
        ["page.io.export"] = "Export settings…",
        ["page.io.import"] = "Import settings…",
        ["page.io.hint"] = "The export bundles five files — config/connections/widgets/pins/actions (including the custom action library); secrets are never included (JSON stores only credentialRef) — re-enter them in the connection after importing as prompted.",
        ["page.io.exported"] = "✓ Exported to {0} (no secrets; the importer must re-enter them).",
        ["page.io.exportFailed"] = "✗ Export failed: {0}",
        ["page.io.refSeparator"] = ", ",
        ["page.io.importReentry"] = "; please re-enter the keys in Connections: {0}",
        ["page.io.imported"] = "✓ Imported {0} connections / {1} widgets / {2} pins / {3} actions{4}.",
        ["page.io.importFailed"] = "✗ Import failed: {0}",
        ["page.desktop.title"] = "Desktop display",
        ["page.desktop.hint"] = "Choose which windows to show, then decide where each component goes. Component visibility and island onboarding live in Component Center.",
        ["page.desktop.statusBarTitle"] = "Desktop status bar",
        ["page.desktop.status.off.title"] = "Off",
        ["page.desktop.status.off.subtitle"] = "Tray entry only",
        ["page.desktop.status.capsule.title"] = "Bottom-right capsule",
        ["page.desktop.status.capsule.subtitle"] = "Shows overall status",
        ["page.desktop.status.island.title"] = "Top floating island",
        ["page.desktop.status.island.subtitle"] = "Optional displayed components",
        ["page.desktop.windowsTitle"] = "Windows & board",
        ["page.desktop.layoutHeader"] = "Desktop component layout (applies after restart)",
        ["page.desktop.layout.panel"] = "Grouped in one window",
        ["page.desktop.layout.floating"] = "Supported components in their own windows",
        ["page.desktop.layoutHint"] = "After switching to separate windows, the remaining components can stay in the shared panel.",
        ["page.desktop.numericHeader"] = "Show numbers & quotas on desktop",
        ["page.desktop.numericHint"] = "Applies to both the shared panel and separate windows.",
        ["page.desktop.boardHeader"] = "Allow opening the board",
        ["page.desktop.boardHint"] = "Open with {0}, the tray menu or the floating island.",
        ["page.desktop.opacityHeader"] = "Window opacity",
        ["page.desktop.edgeHint"] = "Dragging the desktop panel to a screen edge collapses it to a strip (shared panel only; separate floating windows do not collapse).",
        ["page.desktop.hiddenCapsule"] = "The current \"Bottom-right capsule\" mode has no desktop floating components; desktop component layout / numbers toggle / edge collapse are hidden; switch back to \"Top floating island\" to restore them.",
        ["page.desktop.hiddenOff"] = "The current \"Off\" mode has no floating windows; desktop floating settings are hidden; switch back to \"Top floating island\" or \"Bottom-right capsule\" to restore them.",
        ["page.theme.title"] = "Theme",
        ["page.theme.paletteTitle"] = "Color scheme",
        ["page.theme.hint"] = "Theme and colors apply immediately (no restart); custom level colors live in the \"More options\" fold below.",
        ["page.appearance.title"] = "Appearance",
        ["page.theme.card.system"] = "Follow system",
        ["page.theme.card.light"] = "Light",
        ["page.theme.card.dark"] = "Dark",
        ["page.theme.checkName"] = "{0} selected badge",
        ["page.theme.swatch.brand"] = "Brand",
        ["page.theme.swatch.accent"] = "Accent",
        ["page.theme.swatch.background"] = "Background",
        ["page.theme.swatch.text"] = "Text",
        ["page.theme.swatch.success"] = "Success",
        ["page.theme.swatch.warning"] = "Warning",
        ["page.theme.colorHeader"] = "{0} (blank = default {1})",
        ["page.theme.color.info"] = "Info",
        ["page.theme.color.success"] = "Success",
        ["page.theme.color.warning"] = "Warning",
        ["page.theme.color.error"] = "Error",
        ["page.theme.color.critical"] = "Critical",
        ["page.theme.color.offline"] = "Offline",
        ["page.theme.colorInvalid"] = "✗ {0} is not a valid color (#RRGGBB or #AARRGGBB).",
        ["page.theme.colorSaved"] = "✓ {0} saved.",
        ["page.theme.reset"] = "Reset to defaults",
        ["page.theme.resetDone"] = "✓ Reset to the default palette.",
        ["page.motion.modeHeader"] = "Motion level",
        ["page.motion.mode.full"] = "Full",
        ["page.motion.mode.reduced"] = "Reduced (default)",
        ["page.motion.mode.off"] = "Off",
        ["page.motion.intensityHeader"] = "Motion intensity",
        ["page.motion.moreOptions"] = "More options (level colors & motion intensity)",
        ["page.progress.header"] = "Quota display style",
        ["page.progress.bar"] = "Progress bar (default: bottom bar + percentage readout)",
        ["page.progress.pool"] = "Round pool fill (legacy effect: water level = progress, turns red when full)",
        ["page.progress.aquarium"] = "Filling tank (the whole tile fills left to right: water surface advance = usage)",
        ["page.progress.note"] = "This setting governs the global quota display for traditional rendering (components without a display style); switching applies immediately. Surfaces chosen per component under \"Display style\" are unaffected — to return to traditional rendering use \"Restore default\" in Component Center.",
        ["page.density.header"] = "UI density",
        ["page.density.regular"] = "Regular (default)",
        ["page.density.compact"] = "Compact (spacing ×0.75)",
        ["page.density.spacious"] = "Spacious (spacing ×1.25)",
        ["page.density.hint"] = "Changing the density re-lays out desktop components immediately; detail windows already open pick it up next time they open.",
        ["page.motion.preview.transition"] = "Transition",
        ["page.motion.preview.flash"] = "Flash",
        ["page.motion.preview.breath"] = "Breathe",
        ["page.motion.preview.pulse"] = "Pulse",
        ["page.motion.preview.slide"] = "Slide in",
        ["page.motion.preview.stop"] = "Still",
        ["page.motion.previewNote"] = "Changes preview immediately and are written to config.json appearance; the off level is fully still in preview, and Still resets looping animations.",
        ["page.tree.sizeTierHeader"] = "Size tier (desktop tile height)",
        ["page.tree.sizeTier.compact"] = "Compact",
        ["page.tree.sizeTier.regular"] = "Regular",
        ["page.tree.sizeTier.spacious"] = "Spacious",
        ["page.tree.monitorHeader"] = "Monitor",
        ["page.tree.anchorHeader"] = "Anchor corner",
        ["page.tree.anchor.TopLeft"] = "Top left",
        ["page.tree.anchor.TopRight"] = "Top right",
        ["page.tree.anchor.BottomLeft"] = "Bottom left",
        ["page.tree.anchor.BottomRight"] = "Bottom right",
        ["page.tree.offsetX"] = "Offset X (DIP)",
        ["page.tree.offsetY"] = "Offset Y (DIP)",
        ["page.tree.collapsed"] = "Collapse at edge",
        ["page.tree.collapsedOn"] = "Collapsed",
        ["page.tree.collapsedOff"] = "Expanded",
        ["page.tree.saveLayout"] = "Save desktop layout",
        ["page.tree.typeHeader"] = "Type",
        ["page.tree.idHeader"] = "Id (binding target; blank = anonymous)",
        ["page.tree.propsHeader"] = "Props JSON (string keys and values; {} = empty)",
        ["page.tree.applyNode"] = "Apply node changes",
        ["page.tree.addChild"] = "Add child node",
        ["page.tree.deleteNode"] = "Delete selected",
        ["page.tree.refreshTree"] = "Refresh tree from JSON",
        ["page.tree.surfaceHeader"] = "Surface",
        ["page.tree.addSurface"] = "Add surface",
        ["page.tree.jsonHeader"] = "Component tree JSON (surface key → tree root; saving empty clears the tree back to traditional rendering; tree edits sync here)",
        ["page.tree.saveTree"] = "Save component tree",
        ["page.tree.layoutNote"] = "Desktop layout (shared by all pinned components; written to widgets.json + pins.json)",
        ["page.tree.treeNote"] = "Component tree (select a node to edit; actions sync the JSON box below)",
        ["page.tree.monitorDisconnected"] = "{0} (disconnected)",
        ["page.tree.typeUnregistered"] = "{0} (unregistered)",
        ["page.tree.newNodeText"] = "New node",
        ["page.tree.problemSeparator"] = "; ",
        ["page.tree.fb.selectFirst"] = "✗ Select a node in the tree first.",
        ["page.tree.fb.typeRequired"] = "✗ Type cannot be empty.",
        ["page.tree.fb.propsInvalid"] = "✗ Props parse failed (nothing changed): {0}",
        ["page.tree.fb.nodeUpdated"] = "✓ Node updated (JSON box synced; click \"Save component tree\" to persist).",
        ["page.tree.fb.selectParent"] = "✗ Select the parent node first (a surface root or child node).",
        ["page.tree.fb.childAdded"] = "✓ Child node (text) added. Click \"Save component tree\" to persist.",
        ["page.tree.fb.selectDelete"] = "✗ Select the node to delete first.",
        ["page.tree.fb.deleted"] = "✓ Deleted (JSON box synced; click \"Save component tree\" to persist).",
        ["page.tree.fb.surfaceExists"] = "✗ Surface {0} already exists (select its root node to edit).",
        ["page.tree.fb.surfaceAdded"] = "✓ Surface {0} added (root column). Click \"Save component tree\" to persist.",
        ["page.tree.fb.rebuilt"] = "✓ Tree rebuilt from JSON ({0} surfaces).",
        ["page.tree.fb.jsonInvalid"] = "✗ JSON parse failed (tree unchanged): {0}",
        ["page.tree.fb.sizeTierSaved"] = "✓ Size tier saved ({0}); desktop tiles re-laid out immediately.",
        ["page.tree.fb.loadFirst"] = "✗ Click \"Component tree\" on a component row first to load the component to edit.",
        ["page.tree.fb.offsetInvalid"] = "✗ Offsets must be finite numbers (not saved).",
        ["page.tree.fb.layoutSavedNone"] = "✓ Desktop layout written to pins.json (no pinned components yet; takes effect once pinned).",
        ["page.tree.fb.layoutSaved"] = "✓ Desktop layout saved ({0} pinned components + pins.json); the host re-lays out immediately.",
        ["page.tree.fb.treeCleared"] = "✓ Component tree cleared — the component is back on traditional rendering (re-rendered immediately).",
        ["page.tree.fb.jsonParseFailed"] = "✗ JSON parse failed (not saved): {0}",
        ["page.tree.fb.noSurfaces"] = "✓ No surface declared — the component is back on traditional rendering (re-rendered immediately).",
        ["page.tree.fb.treeInvalid"] = "✗ Component tree invalid (not saved): {0}",
        ["page.tree.fb.treeSaved"] = "✓ Component tree saved ({0} surfaces); re-rendered immediately from the latest state.",
        ["page.tree.fb.customTree"] = "Custom tree",
        ["page.tree.fb.appliedDirect"] = "✓ Display style applied to {0} on the {1} surface (other surfaces kept, re-rendered immediately); advanced combinations can still use the \"Component tree\" editor.",
        ["page.tree.fb.widgetGone"] = "✗ Component {0} no longer exists (not saved).",
        ["page.tree.fb.appliedReset"] = "✓ Restored default rendering for {0} on the {1} surface (only that surface cleared, others kept, re-rendered immediately).",
        ["page.tree.fb.loadedToEditor"] = "✓ Loaded the tile surface into the component tree editor for {0}; go back to the component page and click \"Save component tree\" to persist.",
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
        // —— I18N-SETTINGS-1 批 4：设置页正文（常规/桌面显示/外观/组件中心/组件树/导入导出）+ Core 刷新/去向/目录词 ——
        ["page.general.title"] = "常规",
        ["page.general.hotkeyHeader"] = "全局热键（如 Ctrl+Alt+B）",
        ["page.general.hotkeyHint"] = "全局热键即时生效（改完即重新注册）；被占用或无效时保留原热键，原因见下一行反馈。",
        ["page.general.startupHeader"] = "开机自启",
        ["page.general.startupHint"] = "写入当前用户注册表 Run 键（保存即时生效）；下次登录 Windows 时随 explorer 自动拉起。",
        ["page.general.themePointerHint"] = "主题在「外观」页选择：卡片式点选，即时生效（跟随系统 / 浅色 / 深色）。",
        ["page.general.languageHint"] = "语言即时作用于看板、托盘与设置窗口（组件显示名按各自配置的标签）。",
        ["page.general.pollHeader"] = "默认刷新间隔（未单独设置的组件）",
        ["page.general.pollHint"] = "默认刷新间隔即时重建调度；只对未单独设置刷新频率的组件生效，组件覆盖优先（组件向导设「此组件刷新频率」）。",
        ["page.general.desktopPointerHint"] = "状态条（关闭/右下角胶囊/顶部悬浮岛）、窗口布局、看板入口、不透明度与贴边收起在「桌面显示」页（即时生效）；组件显隐与上岛在「组件中心」。",
        ["page.hotkey.ok"] = "✓ 热键 {0} 已生效（即时注册）。",
        ["page.hotkey.failed"] = "✗ 热键 {0} 注册失败（被其他程序占用或格式无效），原热键 {1} 仍生效——请在上方框更换后重试。",
        ["poll.preset.default"] = "按组件档位（默认）",
        ["poll.custom.minutes"] = "自定义 · {0} 分钟",
        ["poll.custom.seconds"] = "自定义 · {0} 秒",
        ["poll.custom.mixed"] = "自定义 · {0} 分 {1} 秒",
        ["period.minutes"] = "{0} 分钟",
        ["period.seconds"] = "{0} 秒",
        ["period.mixed"] = "{0} 分 {1} 秒",
        ["refresh.describe.manual"] = "手动刷新 · 不自动拉取",
        ["refresh.describe.component"] = "每 {0} · 此组件刷新频率",
        ["refresh.describe.global"] = "每 {0} · 默认刷新间隔",
        ["refresh.describe.tier"] = "每 {0} · 刷新档 {1}",
        ["placement.label.shown"] = "已显示",
        ["placement.label.unpinned"] = "未钉选",
        ["placement.label.unsupported"] = "不支持钉选",
        ["placement.label.globalhidden"] = "已隐藏",
        ["placement.label.sourcedisabled"] = "来源已停用",
        ["placement.label.numericsuppressed"] = "数值总开关关闭",
        ["placement.label.unknown"] = "未知",
        ["placement.label.onboarded"] = "已上岛",
        ["placement.label.notonboarded"] = "未上岛",
        ["placement.label.islandoff"] = "岛未启用",
        ["placement.label.islandhidden"] = "已隐藏",
        ["placement.label.overflows"] = "收起行溢出",
        ["placement.note.unsupported"] = "类型不支持钉选",
        ["placement.note.globalhidden"] = "已隐藏（同时退出状态聚合）",
        ["placement.note.sourcedisabled"] = "来源已停用",
        ["placement.note.numericsuppressed"] = "「在桌面显示数值和额度」已关闭",
        ["placement.note.unpinned"] = "未钉选到桌面",
        ["placement.note.shown.floating"] = "已显示（独立窗口）",
        ["placement.note.shown.panel"] = "已显示（集中面板）",
        ["placement.note.islandoff"] = "悬浮岛未启用",
        ["placement.note.islandhidden"] = "已隐藏（岛不渲染）",
        ["placement.note.notonboarded"] = "未上岛",
        ["placement.note.overflows"] = "上岛序第 {0} 位，收起行放不下（轮播档可轮到）",
        ["placement.note.onboarded"] = "已上岛 · 第 {0} 位",
        ["catalog.category.status"] = "状态监控",
        ["catalog.category.machine"] = "本机信息",
        ["catalog.category.events"] = "事件与订阅",
        ["catalog.category.quota"] = "额度与用量",
        ["catalog.category.other"] = "其他",
        ["catalog.category.island"] = "悬浮岛",
        ["catalog.island.ring"] = "进度环",
        ["catalog.island.bar"] = "进度条",
        ["page.center.title"] = "组件中心",
        ["page.center.hint"] = "按类型分组的全部可展示组件：勾选=显示到悬浮面板，取消=隐藏（即时生效、重启保留）。钉选与布局数据不受影响，重新勾选即恢复。",
        ["page.center.carrierTitle"] = "展示载体",
        ["page.center.carrierHint"] = "载体入口已统一到「桌面显示」页：状态条三选一（关闭 / 右下角胶囊 / 顶部悬浮岛）+ 窗口与看板（桌面组件布局 / 在桌面显示数值和额度 / 允许打开看板 / 不透明度 / 贴边收起），全部即时生效。",
        ["page.center.emptyHint"] = "尚无组件——先在左侧模块页创建连接与组件，再回这里管理显隐。",
        ["page.center.col.component"] = "组件",
        ["page.center.col.desktop"] = "桌面",
        ["page.center.col.island"] = "悬浮岛",
        ["page.center.col.settings"] = "设置",
        ["page.center.groupCount"] = "{0}（{1}）",
        ["page.center.noSource"] = "未连接来源",
        ["page.center.editStyle"] = "编辑样式",
        ["page.center.joinIsland"] = "加入悬浮岛",
        ["page.center.openSource"] = "打开数据来源",
        ["page.center.hiddenSuffix"] = " · 已隐藏",
        ["page.island.offHint"] = "悬浮岛未启用（桌面显示 → 桌面状态条选「顶部悬浮岛」后可配置岛收起态内容；下方设置已折叠，列表与顺序原样保留）。",
        ["page.island.modeHeader"] = "岛收起态展示方式",
        ["page.island.mode.single"] = "单组件常驻",
        ["page.island.mode.stack"] = "多组件堆叠",
        ["page.island.mode.carousel"] = "徽标+轮播",
        ["page.island.onboardHint"] = "真实组件上岛：勾选=岛收起态按勾选序渲染（虚拟环/条在前、此列表序续后）；取消=不上岛。组件中心勾掉的组件即使上岛也不渲染（全载体消失口径）。",
        ["page.about.version"] = "Beacon 版本：{0}",
        ["page.about.openDownload"] = "打开下载页",
        ["page.about.checkUpdate"] = "检查更新",
        ["page.about.checking"] = "检查中…",
        ["page.about.homepage"] = "项目主页",
        ["page.about.hint"] = "检查更新走 GitHub Releases：仅正式发布参与比较（nightly 预发布不参与；每日构建日期版本恒视为已最新）。启动约 20 秒后自动查一次并缓存，结果仅供提示、不自动安装；升级 = 下载覆盖安装后托盘 Exit 重启（单实例常驻）。",
        ["page.about.remoteNone"] = "远程最新版本：—（未检查）",
        ["page.about.verdictNone"] = "检查结果：未检查（启动约 20 秒后自动查一次，也可手动）",
        ["page.about.checkedNone"] = "最后检查：—",
        ["page.about.remote"] = "远程最新版本：{0}",
        ["page.about.checkedAt"] = "最后检查：{0}",
        ["page.about.verdict.networkFailure"] = "检查结果：无法检查更新（{0}）",
        ["page.about.verdict.upToDate"] = "检查结果：已是最新",
        ["page.about.verdict.updateAvailable"] = "检查结果：有新版本 {0}",
        ["page.about.verdict.incomparable"] = "检查结果：无法比较版本号",
        ["page.io.export"] = "导出配置…",
        ["page.io.import"] = "导入配置…",
        ["page.io.hint"] = "导出包含 config/connections/widgets/pins/actions 五份配置（含自定义动作库）；密钥绝不入包（JSON 只存 credentialRef），导入后按提示在连接里重录。",
        ["page.io.exported"] = "✓ 已导出到 {0}（不含密钥；导入方需重录）。",
        ["page.io.exportFailed"] = "✗ 导出失败：{0}",
        ["page.io.refSeparator"] = "、",
        ["page.io.importReentry"] = "；请在「连接」里重录密钥：{0}",
        ["page.io.imported"] = "✓ 已导入 {0} 连接 / {1} 组件 / {2} 钉选 / {3} 动作{4}。",
        ["page.io.importFailed"] = "✗ 导入失败：{0}",
        ["page.desktop.title"] = "桌面显示",
        ["page.desktop.hint"] = "选择显示窗口，再决定每个组件放在哪里。组件显隐与上岛在「组件中心」。",
        ["page.desktop.statusBarTitle"] = "桌面状态条",
        ["page.desktop.status.off.title"] = "关闭",
        ["page.desktop.status.off.subtitle"] = "只保留托盘入口",
        ["page.desktop.status.capsule.title"] = "右下角胶囊",
        ["page.desktop.status.capsule.subtitle"] = "显示整体状态",
        ["page.desktop.status.island.title"] = "顶部悬浮岛",
        ["page.desktop.status.island.subtitle"] = "可选显示的组件",
        ["page.desktop.windowsTitle"] = "窗口与看板",
        ["page.desktop.layoutHeader"] = "桌面组件布局（重启后生效）",
        ["page.desktop.layout.panel"] = "集中在一个窗口",
        ["page.desktop.layout.floating"] = "支持的组件独立显示",
        ["page.desktop.layoutHint"] = "切换到独立显示后，其余组件仍可留在集中面板。",
        ["page.desktop.numericHeader"] = "在桌面显示数值和额度",
        ["page.desktop.numericHint"] = "同时应用于集中面板和独立窗口。",
        ["page.desktop.boardHeader"] = "允许打开看板",
        ["page.desktop.boardHint"] = "可用 {0}、托盘菜单或悬浮岛打开。",
        ["page.desktop.opacityHeader"] = "窗口不透明度",
        ["page.desktop.edgeHint"] = "把桌面集中面板拖到屏幕边缘时收成细条（只作用于集中面板；独立悬浮窗不收起）。",
        ["page.desktop.hiddenCapsule"] = "当前「右下角胶囊」档没有桌面悬浮组件，桌面组件布局/数值开关/贴边收起已隐藏；切回「顶部悬浮岛」即恢复。",
        ["page.desktop.hiddenOff"] = "当前「关闭」档没有任何悬浮窗，桌面悬浮相关设置已隐藏；切回「顶部悬浮岛」或「右下角胶囊」即恢复。",
        ["page.theme.title"] = "主题",
        ["page.theme.paletteTitle"] = "配色方案",
        ["page.theme.hint"] = "主题与配色即时生效（不重启）；级别色自定义收在下方「更多选项」折叠区。",
        ["page.appearance.title"] = "外观",
        ["page.theme.card.system"] = "跟随系统",
        ["page.theme.card.light"] = "浅色",
        ["page.theme.card.dark"] = "深色",
        ["page.theme.checkName"] = "{0} 选中角标",
        ["page.theme.swatch.brand"] = "主色",
        ["page.theme.swatch.accent"] = "强调",
        ["page.theme.swatch.background"] = "背景",
        ["page.theme.swatch.text"] = "文字",
        ["page.theme.swatch.success"] = "成功",
        ["page.theme.swatch.warning"] = "警告",
        ["page.theme.colorHeader"] = "{0}（留空 = 默认 {1}）",
        ["page.theme.color.info"] = "信息",
        ["page.theme.color.success"] = "成功",
        ["page.theme.color.warning"] = "警告",
        ["page.theme.color.error"] = "错误",
        ["page.theme.color.critical"] = "严重",
        ["page.theme.color.offline"] = "离线",
        ["page.theme.colorInvalid"] = "✗ {0}格式无效（#RRGGBB 或 #AARRGGBB）。",
        ["page.theme.colorSaved"] = "✓ {0}已保存。",
        ["page.theme.reset"] = "重置默认",
        ["page.theme.resetDone"] = "✓ 已重置为默认色表。",
        ["page.motion.modeHeader"] = "动效档位",
        ["page.motion.mode.full"] = "完全",
        ["page.motion.mode.reduced"] = "适度（默认）",
        ["page.motion.mode.off"] = "关闭",
        ["page.motion.intensityHeader"] = "动效强度",
        ["page.motion.moreOptions"] = "更多选项（级别色与动效强度）",
        ["page.progress.header"] = "额度显示方式",
        ["page.progress.bar"] = "进度条（默认：底部条 + 百分比读数）",
        ["page.progress.pool"] = "圆池注水（旧特效：水位=进度，满格变红）",
        ["page.progress.aquarium"] = "注水桶（整桶横灌：水面从左往右推进=用量）",
        ["page.progress.note"] = "此档管传统渲染的全局额度表现（未选展示样式的组件），切换即时生效；组件行「展示样式」所选面不受影响，回传统渲染在组件中心点「恢复传统渲染」。",
        ["page.density.header"] = "界面密度",
        ["page.density.regular"] = "常规（默认）",
        ["page.density.compact"] = "紧凑（组件间距 ×0.75）",
        ["page.density.spacious"] = "宽松（组件间距 ×1.25）",
        ["page.density.hint"] = "界面密度改档即时重排桌面组件；已打开的详情窗下次打开时生效。",
        ["page.motion.preview.transition"] = "过渡",
        ["page.motion.preview.flash"] = "闪烁",
        ["page.motion.preview.breath"] = "呼吸",
        ["page.motion.preview.pulse"] = "脉冲",
        ["page.motion.preview.slide"] = "滑入",
        ["page.motion.preview.stop"] = "静止",
        ["page.motion.previewNote"] = "改动即时预览并写入 config.json appearance；off 档预览即全静止，静止按钮复位循环动画。",
        ["page.tree.sizeTierHeader"] = "尺寸档（桌面 tile 高度）",
        ["page.tree.sizeTier.compact"] = "紧凑",
        ["page.tree.sizeTier.regular"] = "标准",
        ["page.tree.sizeTier.spacious"] = "宽松",
        ["page.tree.monitorHeader"] = "显示器",
        ["page.tree.anchorHeader"] = "锚点角",
        ["page.tree.anchor.TopLeft"] = "左上",
        ["page.tree.anchor.TopRight"] = "右上",
        ["page.tree.anchor.BottomLeft"] = "左下",
        ["page.tree.anchor.BottomRight"] = "右下",
        ["page.tree.offsetX"] = "偏移 X（DIP）",
        ["page.tree.offsetY"] = "偏移 Y（DIP）",
        ["page.tree.collapsed"] = "吸边收起",
        ["page.tree.collapsedOn"] = "收起",
        ["page.tree.collapsedOff"] = "展开",
        ["page.tree.saveLayout"] = "保存桌面布局",
        ["page.tree.typeHeader"] = "类型",
        ["page.tree.idHeader"] = "Id（绑定目标定位；空=匿名）",
        ["page.tree.propsHeader"] = "Props JSON（键值均字符串；{}=空）",
        ["page.tree.applyNode"] = "应用节点修改",
        ["page.tree.addChild"] = "添加子节点",
        ["page.tree.deleteNode"] = "删除选中",
        ["page.tree.refreshTree"] = "从 JSON 刷新树",
        ["page.tree.surfaceHeader"] = "面",
        ["page.tree.addSurface"] = "添加面",
        ["page.tree.jsonHeader"] = "组件树 JSON（surface 键 → 树根；留空保存=清空树回传统渲染；树编辑会同步本框）",
        ["page.tree.saveTree"] = "保存组件树",
        ["page.tree.layoutNote"] = "桌面布局（全部钉选组件共享；写入 widgets.json + pins.json）",
        ["page.tree.treeNote"] = "组件树（选中节点编辑；操作同步下方 JSON 框）",
        ["page.tree.monitorDisconnected"] = "{0}（已断开）",
        ["page.tree.typeUnregistered"] = "{0}（未注册）",
        ["page.tree.newNodeText"] = "新节点",
        ["page.tree.problemSeparator"] = "；",
        ["page.tree.fb.selectFirst"] = "✗ 先在树中选中一个节点。",
        ["page.tree.fb.typeRequired"] = "✗ 类型不能为空。",
        ["page.tree.fb.propsInvalid"] = "✗ Props 解析失败（未修改）：{0}",
        ["page.tree.fb.nodeUpdated"] = "✓ 节点已修改（已同步 JSON 框；点「保存组件树」落盘）。",
        ["page.tree.fb.selectParent"] = "✗ 先选中父节点（面根或子节点）。",
        ["page.tree.fb.childAdded"] = "✓ 已添加子节点（text）。点「保存组件树」落盘。",
        ["page.tree.fb.selectDelete"] = "✗ 先选中要删除的节点。",
        ["page.tree.fb.deleted"] = "✓ 已删除（已同步 JSON 框；点「保存组件树」落盘）。",
        ["page.tree.fb.surfaceExists"] = "✗ 面 {0} 已存在（选中其根节点编辑）。",
        ["page.tree.fb.surfaceAdded"] = "✓ 面 {0} 已添加（根 column）。点「保存组件树」落盘。",
        ["page.tree.fb.rebuilt"] = "✓ 树已按 JSON 重建（{0} 个面）。",
        ["page.tree.fb.jsonInvalid"] = "✗ JSON 解析失败（树未动）：{0}",
        ["page.tree.fb.sizeTierSaved"] = "✓ 尺寸档已保存（{0}），桌面 tile 即时重排。",
        ["page.tree.fb.loadFirst"] = "✗ 先点组件行的「组件树」载入要编辑的组件。",
        ["page.tree.fb.offsetInvalid"] = "✗ 偏移必须是有限数字（未保存）。",
        ["page.tree.fb.layoutSavedNone"] = "✓ 桌面布局已写入 pins.json（当前无钉选组件，钉选后生效）。",
        ["page.tree.fb.layoutSaved"] = "✓ 桌面布局已保存（{0} 个钉选组件 + pins.json），宿主即时重排。",
        ["page.tree.fb.treeCleared"] = "✓ 组件树已清空——该组件回传统渲染（展示面已即时重渲）。",
        ["page.tree.fb.jsonParseFailed"] = "✗ JSON 解析失败（未保存）：{0}",
        ["page.tree.fb.noSurfaces"] = "✓ 无 surface 声明——该组件回传统渲染（展示面已即时重渲）。",
        ["page.tree.fb.treeInvalid"] = "✗ 组件树非法（未保存）：{0}",
        ["page.tree.fb.treeSaved"] = "✓ 组件树已保存（{0} 个 surface）；展示面已按最新状态即时重渲。",
        ["page.tree.fb.customTree"] = "自定义树",
        ["page.tree.fb.appliedDirect"] = "✓ 已应用展示样式到 {0} 的 {1} 面（其余面保留，即时重渲）；高级组合仍可走「组件树」编辑器。",
        ["page.tree.fb.widgetGone"] = "✗ 组件 {0} 已不存在（未保存）。",
        ["page.tree.fb.appliedReset"] = "✓ 已恢复 {0} 的 {1} 面默认渲染（仅该面清空，其余面保留，即时重渲）。",
        ["page.tree.fb.loadedToEditor"] = "✓ 已载入 tile 面到 {0} 的组件树编辑器；回组件页点「保存组件树」落盘。",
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

    // —— I18N-SETTINGS-1 批 4：设置页正文 + Core 刷新/去向/目录词（调用点不散字符串键；含 {n} 槽位的为方法） ——
    // 常规页 + 热键反馈
    public static string PageGeneralTitle => Get("page.general.title");
    public static string PageGeneralHotkeyHeader => Get("page.general.hotkeyHeader");
    public static string PageGeneralHotkeyHint => Get("page.general.hotkeyHint");
    public static string PageGeneralStartupHeader => Get("page.general.startupHeader");
    public static string PageGeneralStartupHint => Get("page.general.startupHint");
    public static string PageGeneralThemePointerHint => Get("page.general.themePointerHint");
    public static string PageGeneralLanguageHint => Get("page.general.languageHint");
    public static string PageGeneralPollHeader => Get("page.general.pollHeader");
    public static string PageGeneralPollHint => Get("page.general.pollHint");
    public static string PageGeneralDesktopPointerHint => Get("page.general.desktopPointerHint");
    public static string PageHotkeyOk(string effective) => Format("page.hotkey.ok", effective);
    public static string PageHotkeyFailed(string attempted, string effective) => Format("page.hotkey.failed", attempted, effective);
    // 刷新间隔档位与人话描述（Core PollIntervalOptions / RefreshIntervalResolver）
    public static string PollPresetDefault => Get("poll.preset.default");
    public static string PollCustomMinutes(int minutes) => Format("poll.custom.minutes", minutes);
    public static string PollCustomSeconds(int seconds) => Format("poll.custom.seconds", seconds);
    public static string PollCustomMixed(int minutes, int seconds) => Format("poll.custom.mixed", minutes, seconds);
    public static string PeriodMinutes(int minutes) => Format("period.minutes", minutes);
    public static string PeriodSeconds(int seconds) => Format("period.seconds", seconds);
    public static string PeriodMixed(int minutes, int seconds) => Format("period.mixed", minutes, seconds);
    public static string RefreshDescribeManual => Get("refresh.describe.manual");
    public static string RefreshDescribeComponent(string period) => Format("refresh.describe.component", period);
    public static string RefreshDescribeGlobal(string period) => Format("refresh.describe.global", period);
    public static string RefreshDescribeTier(string period, string tier) => Format("refresh.describe.tier", period, tier);
    // 组件去向（Core ComponentPlacement）
    public static string PlacementLabelShown => Get("placement.label.shown");
    public static string PlacementLabelUnpinned => Get("placement.label.unpinned");
    public static string PlacementLabelUnsupported => Get("placement.label.unsupported");
    public static string PlacementLabelGlobalhidden => Get("placement.label.globalhidden");
    public static string PlacementLabelSourcedisabled => Get("placement.label.sourcedisabled");
    public static string PlacementLabelNumericsuppressed => Get("placement.label.numericsuppressed");
    public static string PlacementLabelUnknown => Get("placement.label.unknown");
    public static string PlacementLabelOnboarded => Get("placement.label.onboarded");
    public static string PlacementLabelNotonboarded => Get("placement.label.notonboarded");
    public static string PlacementLabelIslandoff => Get("placement.label.islandoff");
    public static string PlacementLabelIslandhidden => Get("placement.label.islandhidden");
    public static string PlacementLabelOverflows => Get("placement.label.overflows");
    public static string PlacementNoteUnsupported => Get("placement.note.unsupported");
    public static string PlacementNoteGlobalhidden => Get("placement.note.globalhidden");
    public static string PlacementNoteSourcedisabled => Get("placement.note.sourcedisabled");
    public static string PlacementNoteNumericsuppressed => Get("placement.note.numericsuppressed");
    public static string PlacementNoteUnpinned => Get("placement.note.unpinned");
    public static string PlacementNoteShownFloating => Get("placement.note.shown.floating");
    public static string PlacementNoteShownPanel => Get("placement.note.shown.panel");
    public static string PlacementNoteIslandoff => Get("placement.note.islandoff");
    public static string PlacementNoteIslandhidden => Get("placement.note.islandhidden");
    public static string PlacementNoteNotonboarded => Get("placement.note.notonboarded");
    public static string PlacementNoteOverflows(int rank) => Format("placement.note.overflows", rank);
    public static string PlacementNoteOnboarded(int rank) => Format("placement.note.onboarded", rank);
    // 组件中心目录（Core ComponentCenterCatalog）
    public static string CatalogCategoryStatus => Get("catalog.category.status");
    public static string CatalogCategoryMachine => Get("catalog.category.machine");
    public static string CatalogCategoryEvents => Get("catalog.category.events");
    public static string CatalogCategoryQuota => Get("catalog.category.quota");
    public static string CatalogCategoryOther => Get("catalog.category.other");
    public static string CatalogCategoryIsland => Get("catalog.category.island");
    public static string CatalogIslandRing => Get("catalog.island.ring");
    public static string CatalogIslandBar => Get("catalog.island.bar");
    // 组件中心页 + 岛区
    public static string PageCenterTitle => Get("page.center.title");
    public static string PageCenterHint => Get("page.center.hint");
    public static string PageCenterCarrierTitle => Get("page.center.carrierTitle");
    public static string PageCenterCarrierHint => Get("page.center.carrierHint");
    public static string PageCenterEmptyHint => Get("page.center.emptyHint");
    public static string PageCenterColComponent => Get("page.center.col.component");
    public static string PageCenterColDesktop => Get("page.center.col.desktop");
    public static string PageCenterColIsland => Get("page.center.col.island");
    public static string PageCenterColSettings => Get("page.center.col.settings");
    public static string PageCenterGroupCount(string name, int count) => Format("page.center.groupCount", name, count);
    public static string PageCenterNoSource => Get("page.center.noSource");
    public static string PageCenterEditStyle => Get("page.center.editStyle");
    public static string PageCenterJoinIsland => Get("page.center.joinIsland");
    public static string PageCenterOpenSource => Get("page.center.openSource");
    public static string PageCenterHiddenSuffix => Get("page.center.hiddenSuffix");
    public static string PageIslandOffHint => Get("page.island.offHint");
    public static string PageIslandModeHeader => Get("page.island.modeHeader");
    public static string PageIslandModeSingle => Get("page.island.mode.single");
    public static string PageIslandModeStack => Get("page.island.mode.stack");
    public static string PageIslandModeCarousel => Get("page.island.mode.carousel");
    public static string PageIslandOnboardHint => Get("page.island.onboardHint");
    // 关于区
    public static string PageAboutVersion(string version) => Format("page.about.version", version);
    public static string PageAboutOpenDownload => Get("page.about.openDownload");
    public static string PageAboutCheckUpdate => Get("page.about.checkUpdate");
    public static string PageAboutChecking => Get("page.about.checking");
    public static string PageAboutHomepage => Get("page.about.homepage");
    public static string PageAboutHint => Get("page.about.hint");
    public static string PageAboutRemoteNone => Get("page.about.remoteNone");
    public static string PageAboutVerdictNone => Get("page.about.verdictNone");
    public static string PageAboutCheckedNone => Get("page.about.checkedNone");
    public static string PageAboutRemote(string tag) => Format("page.about.remote", tag);
    public static string PageAboutCheckedAt(string time) => Format("page.about.checkedAt", time);
    public static string PageAboutVerdictNetworkFailure(string time) => Format("page.about.verdict.networkFailure", time);
    public static string PageAboutVerdictUpToDate => Get("page.about.verdict.upToDate");
    public static string PageAboutVerdictUpdateAvailable(string tag) => Format("page.about.verdict.updateAvailable", tag);
    public static string PageAboutVerdictIncomparable => Get("page.about.verdict.incomparable");
    // 导入导出
    public static string PageIoExport => Get("page.io.export");
    public static string PageIoImport => Get("page.io.import");
    public static string PageIoHint => Get("page.io.hint");
    public static string PageIoExported(string path) => Format("page.io.exported", path);
    public static string PageIoExportFailed(string message) => Format("page.io.exportFailed", message);
    public static string PageIoRefSeparator => Get("page.io.refSeparator");
    public static string PageIoImportReentry(string refs) => Format("page.io.importReentry", refs);
    public static string PageIoImported(int connections, int widgets, int pins, int actions, string reentry) => Format("page.io.imported", connections, widgets, pins, actions, reentry);
    public static string PageIoImportFailed(string message) => Format("page.io.importFailed", message);
    // 桌面显示页
    public static string PageDesktopTitle => Get("page.desktop.title");
    public static string PageDesktopHint => Get("page.desktop.hint");
    public static string PageDesktopStatusBarTitle => Get("page.desktop.statusBarTitle");
    public static string PageDesktopStatusOffTitle => Get("page.desktop.status.off.title");
    public static string PageDesktopStatusOffSubtitle => Get("page.desktop.status.off.subtitle");
    public static string PageDesktopStatusCapsuleTitle => Get("page.desktop.status.capsule.title");
    public static string PageDesktopStatusCapsuleSubtitle => Get("page.desktop.status.capsule.subtitle");
    public static string PageDesktopStatusIslandTitle => Get("page.desktop.status.island.title");
    public static string PageDesktopStatusIslandSubtitle => Get("page.desktop.status.island.subtitle");
    public static string PageDesktopWindowsTitle => Get("page.desktop.windowsTitle");
    public static string PageDesktopLayoutHeader => Get("page.desktop.layoutHeader");
    public static string PageDesktopLayoutPanel => Get("page.desktop.layout.panel");
    public static string PageDesktopLayoutFloating => Get("page.desktop.layout.floating");
    public static string PageDesktopLayoutHint => Get("page.desktop.layoutHint");
    public static string PageDesktopNumericHeader => Get("page.desktop.numericHeader");
    public static string PageDesktopNumericHint => Get("page.desktop.numericHint");
    public static string PageDesktopBoardHeader => Get("page.desktop.boardHeader");
    public static string PageDesktopBoardHint(string hotkey) => Format("page.desktop.boardHint", hotkey);
    public static string PageDesktopOpacityHeader => Get("page.desktop.opacityHeader");
    public static string PageDesktopEdgeHint => Get("page.desktop.edgeHint");
    public static string PageDesktopHiddenCapsule => Get("page.desktop.hiddenCapsule");
    public static string PageDesktopHiddenOff => Get("page.desktop.hiddenOff");
    // 外观页（主题/配色/级别色/动效/额度显示/密度）
    public static string PageThemeTitle => Get("page.theme.title");
    public static string PageThemePaletteTitle => Get("page.theme.paletteTitle");
    public static string PageThemeHint => Get("page.theme.hint");
    public static string PageAppearanceTitle => Get("page.appearance.title");
    public static string PageThemeCardSystem => Get("page.theme.card.system");
    public static string PageThemeCardLight => Get("page.theme.card.light");
    public static string PageThemeCardDark => Get("page.theme.card.dark");
    public static string PageThemeCheckName(string label) => Format("page.theme.checkName", label);
    public static string PageThemeSwatchBrand => Get("page.theme.swatch.brand");
    public static string PageThemeSwatchAccent => Get("page.theme.swatch.accent");
    public static string PageThemeSwatchBackground => Get("page.theme.swatch.background");
    public static string PageThemeSwatchText => Get("page.theme.swatch.text");
    public static string PageThemeSwatchSuccess => Get("page.theme.swatch.success");
    public static string PageThemeSwatchWarning => Get("page.theme.swatch.warning");
    public static string PageThemeColorHeader(string label, string hex) => Format("page.theme.colorHeader", label, hex);
    public static string PageThemeColorInfo => Get("page.theme.color.info");
    public static string PageThemeColorSuccess => Get("page.theme.color.success");
    public static string PageThemeColorWarning => Get("page.theme.color.warning");
    public static string PageThemeColorError => Get("page.theme.color.error");
    public static string PageThemeColorCritical => Get("page.theme.color.critical");
    public static string PageThemeColorOffline => Get("page.theme.color.offline");
    public static string PageThemeColorInvalid(string label) => Format("page.theme.colorInvalid", label);
    public static string PageThemeColorSaved(string label) => Format("page.theme.colorSaved", label);
    public static string PageThemeReset => Get("page.theme.reset");
    public static string PageThemeResetDone => Get("page.theme.resetDone");
    public static string PageMotionModeHeader => Get("page.motion.modeHeader");
    public static string PageMotionModeFull => Get("page.motion.mode.full");
    public static string PageMotionModeReduced => Get("page.motion.mode.reduced");
    public static string PageMotionModeOff => Get("page.motion.mode.off");
    public static string PageMotionIntensityHeader => Get("page.motion.intensityHeader");
    public static string PageMotionMoreOptions => Get("page.motion.moreOptions");
    public static string PageProgressHeader => Get("page.progress.header");
    public static string PageProgressBar => Get("page.progress.bar");
    public static string PageProgressPool => Get("page.progress.pool");
    public static string PageProgressAquarium => Get("page.progress.aquarium");
    public static string PageProgressNote => Get("page.progress.note");
    public static string PageDensityHeader => Get("page.density.header");
    public static string PageDensityRegular => Get("page.density.regular");
    public static string PageDensityCompact => Get("page.density.compact");
    public static string PageDensitySpacious => Get("page.density.spacious");
    public static string PageDensityHint => Get("page.density.hint");
    public static string PageMotionPreviewTransition => Get("page.motion.preview.transition");
    public static string PageMotionPreviewFlash => Get("page.motion.preview.flash");
    public static string PageMotionPreviewBreath => Get("page.motion.preview.breath");
    public static string PageMotionPreviewPulse => Get("page.motion.preview.pulse");
    public static string PageMotionPreviewSlide => Get("page.motion.preview.slide");
    public static string PageMotionPreviewStop => Get("page.motion.preview.stop");
    public static string PageMotionPreviewNote => Get("page.motion.previewNote");
    // 组件实例面：尺寸档/桌面布局/组件树编辑器
    public static string PageTreeSizeTierHeader => Get("page.tree.sizeTierHeader");
    public static string PageTreeSizeTierCompact => Get("page.tree.sizeTier.compact");
    public static string PageTreeSizeTierRegular => Get("page.tree.sizeTier.regular");
    public static string PageTreeSizeTierSpacious => Get("page.tree.sizeTier.spacious");
    public static string PageTreeMonitorHeader => Get("page.tree.monitorHeader");
    public static string PageTreeAnchorHeader => Get("page.tree.anchorHeader");
    public static string PageTreeAnchorTopLeft => Get("page.tree.anchor.TopLeft");
    public static string PageTreeAnchorTopRight => Get("page.tree.anchor.TopRight");
    public static string PageTreeAnchorBottomLeft => Get("page.tree.anchor.BottomLeft");
    public static string PageTreeAnchorBottomRight => Get("page.tree.anchor.BottomRight");
    public static string PageTreeOffsetX => Get("page.tree.offsetX");
    public static string PageTreeOffsetY => Get("page.tree.offsetY");
    public static string PageTreeCollapsed => Get("page.tree.collapsed");
    public static string PageTreeCollapsedOn => Get("page.tree.collapsedOn");
    public static string PageTreeCollapsedOff => Get("page.tree.collapsedOff");
    public static string PageTreeSaveLayout => Get("page.tree.saveLayout");
    public static string PageTreeTypeHeader => Get("page.tree.typeHeader");
    public static string PageTreeIdHeader => Get("page.tree.idHeader");
    public static string PageTreePropsHeader => Get("page.tree.propsHeader");
    public static string PageTreeApplyNode => Get("page.tree.applyNode");
    public static string PageTreeAddChild => Get("page.tree.addChild");
    public static string PageTreeDeleteNode => Get("page.tree.deleteNode");
    public static string PageTreeRefreshTree => Get("page.tree.refreshTree");
    public static string PageTreeSurfaceHeader => Get("page.tree.surfaceHeader");
    public static string PageTreeAddSurface => Get("page.tree.addSurface");
    public static string PageTreeJsonHeader => Get("page.tree.jsonHeader");
    public static string PageTreeSaveTree => Get("page.tree.saveTree");
    public static string PageTreeLayoutNote => Get("page.tree.layoutNote");
    public static string PageTreeTreeNote => Get("page.tree.treeNote");
    public static string PageTreeMonitorDisconnected(string monitor) => Format("page.tree.monitorDisconnected", monitor);
    public static string PageTreeTypeUnregistered(string type) => Format("page.tree.typeUnregistered", type);
    public static string PageTreeNewNodeText => Get("page.tree.newNodeText");
    public static string PageTreeProblemSeparator => Get("page.tree.problemSeparator");
    public static string PageTreeFeedbackSelectFirst => Get("page.tree.fb.selectFirst");
    public static string PageTreeFeedbackTypeRequired => Get("page.tree.fb.typeRequired");
    public static string PageTreeFeedbackPropsInvalid(string message) => Format("page.tree.fb.propsInvalid", message);
    public static string PageTreeFeedbackNodeUpdated => Get("page.tree.fb.nodeUpdated");
    public static string PageTreeFeedbackSelectParent => Get("page.tree.fb.selectParent");
    public static string PageTreeFeedbackChildAdded => Get("page.tree.fb.childAdded");
    public static string PageTreeFeedbackSelectDelete => Get("page.tree.fb.selectDelete");
    public static string PageTreeFeedbackDeleted => Get("page.tree.fb.deleted");
    public static string PageTreeFeedbackSurfaceExists(string surface) => Format("page.tree.fb.surfaceExists", surface);
    public static string PageTreeFeedbackSurfaceAdded(string surface) => Format("page.tree.fb.surfaceAdded", surface);
    public static string PageTreeFeedbackRebuilt(int count) => Format("page.tree.fb.rebuilt", count);
    public static string PageTreeFeedbackJsonInvalid(string message) => Format("page.tree.fb.jsonInvalid", message);
    public static string PageTreeFeedbackSizeTierSaved(string tier) => Format("page.tree.fb.sizeTierSaved", tier);
    public static string PageTreeFeedbackLoadFirst => Get("page.tree.fb.loadFirst");
    public static string PageTreeFeedbackOffsetInvalid => Get("page.tree.fb.offsetInvalid");
    public static string PageTreeFeedbackLayoutSavedNone => Get("page.tree.fb.layoutSavedNone");
    public static string PageTreeFeedbackLayoutSaved(int count) => Format("page.tree.fb.layoutSaved", count);
    public static string PageTreeFeedbackTreeCleared => Get("page.tree.fb.treeCleared");
    public static string PageTreeFeedbackJsonParseFailed(string message) => Format("page.tree.fb.jsonParseFailed", message);
    public static string PageTreeFeedbackNoSurfaces => Get("page.tree.fb.noSurfaces");
    public static string PageTreeFeedbackTreeInvalid(string problems) => Format("page.tree.fb.treeInvalid", problems);
    public static string PageTreeFeedbackTreeSaved(int count) => Format("page.tree.fb.treeSaved", count);
    public static string PageTreeFeedbackCustomTree => Get("page.tree.fb.customTree");
    public static string PageTreeFeedbackAppliedDirect(string widgetId, string surface) => Format("page.tree.fb.appliedDirect", widgetId, surface);
    public static string PageTreeFeedbackWidgetGone(string widgetId) => Format("page.tree.fb.widgetGone", widgetId);
    public static string PageTreeFeedbackAppliedReset(string widgetId, string surface) => Format("page.tree.fb.appliedReset", widgetId, surface);
    public static string PageTreeFeedbackLoadedToEditor(string widgetId) => Format("page.tree.fb.loadedToEditor", widgetId);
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
    private static string Format(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, Get(key), args);
}
