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

internal sealed partial class SettingsWindow
{
    // —— 连接：列表 + 表单 + 测试（B-801；token 只进 DPAPI） ——

    // SET-UX-09：连接测试状态会话记录（不落盘——重启回「已保存 · 待验证」）：id → (状态, 明细)
    private readonly Dictionary<string, (string State, string Detail)> _connectionTestStates = [];
    private readonly Dictionary<string, TextBlock> _connectionStateLabels = []; // id → 行内状态 chip（行重建时清）

    /// <summary>设备流刚写入的凭据引用：SaveConnectionAsync 据此保留 OAuth 元数据；
    /// 手工粘贴 PAT 时清理旧 refresh 元数据，避免 PAT 与过期 OAuth token 混用。</summary>
    private string? _deviceFlowCredentialRef;

    /// <summary>连接类型下拉当前 raw key：Content 是人话，Tag 才是真实类型。</summary>
    private static string? SelectedConnectionType(ComboBox? box)
        => box?.SelectedItem is ComboBoxItem { Tag: { } tag }
            ? tag.ToString()
            : box?.SelectedItem?.ToString();

    /// <summary>连接表单。lockType 非空 = Provider 模块页（类型锁定，凭证/端点提示按类型定制）。</summary>
    private UIElement BuildConnectionEditor(string? lockType)
    {
        _connTypeBox = new ComboBox { Header = UiStrings.ConnType, Width = 160, IsEnabled = lockType is null };
        IEnumerable<string> types = lockType is { } locked ? [locked] : _runtime.ConnectionProviders.Keys;
        foreach (var type in types)
        {
            // 下拉只给人话，raw type 存 Tag：保存/编辑/显隐仍按真实 key，用户不再看到 bigmodel 这类内部标识。
            _connTypeBox.Items.Add(new ComboBoxItem { Content = UiStrings.ConnTypeLabel(type), Tag = type });
        }
        if (_connTypeBox.Items.Count > 0)
        {
            _connTypeBox.SelectedIndex = 0;
        }
        _connIdBox = new TextBox { Header = UiStrings.ConnName, Width = 200, PlaceholderText = ConnectionIdHint(lockType) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connIdBox, "conn-id-box"); // UIA 取证：save-flow 驱动
        _connIdBox.Text = PrefillConnectionId(lockType); // 预填唯一 Id：不改即用，改了以用户为准（不再强制手填）
        _connTypeBox.SelectionChanged += (_, _) => PrefillConnectionIdIfUntouched();
        _connTypeBox.SelectionChanged += (_, _) => SyncUsageBoxVisibility();
        // SOURCES-UX：长说明从 Header 挪到输入框下方 hint（Header 超长会换行成三行，见截图）；
        // Header 只留短标签，宽度按卡片自治（不再固定 280 导致右侧留白）。
        _connEndpointBox = new TextBox { Header = ConnectionEndpointShortLabel(lockType), PlaceholderText = ConnectionEndpointHint(lockType) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connEndpointBox, "conn-endpoint-box");
        _connUsageBox = new TextBox
        {
            Header = UiStrings.ConnUsageEndpoint,
            PlaceholderText = UiStrings.ConnUsageEndpointPlaceholder,
            Visibility = Visibility.Collapsed,
        };
        _connTokenBox = new PasswordBox { Header = ConnectionTokenShortLabel(lockType) };
        _connConsoleBox = new PasswordBox
        {
            Header = UiStrings.ConnConsoleCookie,
            Width = 280,
            PlaceholderText = UiStrings.ConnConsoleCookiePlaceholder,
            Visibility = Visibility.Collapsed,
        };
        _connGitHubLoginButton = new Button { Content = UiStrings.ConnGitHubLogin, Visibility = Visibility.Collapsed };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connGitHubLoginButton, "conn-github-login-button");
        _connGitHubLoginButton.Click += async (_, _) => await RunGitHubDeviceFlowAsync();
        _connGitHubReposButton = new Button { Content = UiStrings.ConnGitHubRepos, Visibility = Visibility.Collapsed };
        _connGitHubReposButton.Click += (_, _) => PickGitHubRepos();
        _connMimoLoginButton = new Button { Content = UiStrings.ConnMimoLogin, Visibility = Visibility.Collapsed };
        _connMimoLoginButton.Click += (_, _) => new MiMoCookieCaptureWindow(
            _runtime.Secrets,
            (message, error) => Feedback(_connFeedback, message, error),
            OnMimoCookieCaptured,
            CurrentMiMoConsoleCredentialRef()).Show();

        var gitHubRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        gitHubRow.Children.Add(_connGitHubLoginButton);
        gitHubRow.Children.Add(_connGitHubReposButton);

        _connSaveButton = new Button { Content = UiStrings.ConnSave };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connSaveButton, "conn-save-button");
        _connSaveButton.Click += async (_, _) => await SaveConnectionAsync();
        var cancel = new Button { Content = UiStrings.ConnCancelEdit };
        cancel.Click += (_, _) => ResetConnectionEditor();

        var form = new StackPanel { Spacing = 10, Padding = new Thickness(0, 2, 0, 0) };
        // SOURCES-UX：类型/名称等宽并排（原固定宽度并排后右侧一大块留白）
        var idRow = new Grid { ColumnSpacing = 12 };
        idRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        idRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        Grid.SetColumn(_connTypeBox, 0);
        Grid.SetColumn(_connIdBox, 1);
        idRow.Children.Add(_connTypeBox);
        idRow.Children.Add(_connIdBox);
        form.Children.Add(idRow);
        // 每个字段：短 Header 的控件 + 下方浅色说明（长说明曾塞进 Header，换行成三行）
        form.Children.Add(_connEndpointBox);
        form.Children.Add(FieldHint(ConnectionEndpointHeader(lockType)));
        form.Children.Add(_connUsageBox);
        form.Children.Add(_connTokenBox);
        form.Children.Add(FieldHint(ConnectionTokenHeader(lockType)));
        form.Children.Add(_connConsoleBox);
        form.Children.Add(gitHubRow);
        form.Children.Add(_connMimoLoginButton);
        form.Children.Add(BuildAdvancedConnectionSection());
        SyncUsageBoxVisibility();
        // 保存/取消贴 form 底部、右对齐（WinUI 惯例主操作居右）
        form.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DesignTokens.RowInline,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { cancel, _connSaveButton },
        });
        return Card(form, 14);
    }

    /// <summary>高级配置折叠区：把 ConnectionConfig.Settings 中真实被 Provider 读取的键暴露出来，
    /// 不再要求用户手改 config.json。键名留在 Tag/自动化锚里，用户只看到人话标签。</summary>
    private UIElement BuildAdvancedConnectionSection()
    {
        _connAdvancedFields.Clear();
        _connAdvancedBoxes.Clear();
        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(FieldHint(UiStrings.ConnAdvancedHint));

        void AddText(string key, string label, string placeholder = "")
        {
            var box = new TextBox { Header = label, PlaceholderText = placeholder, Tag = key };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(box, $"conn-adv-{key}");
            var row = new StackPanel { Spacing = 2, Children = { box } };
            _connAdvancedBoxes[key] = box;
            _connAdvancedFields[key] = row;
            content.Children.Add(row);
        }

        _connAdvancedMethodBox = new ComboBox { Header = UiStrings.ConnAdvancedMethod, Tag = "http_method" };
        foreach (var method in new[] { "", "GET", "POST", "PUT", "PATCH", "DELETE" })
        {
            _connAdvancedMethodBox.Items.Add(new ComboBoxItem
            {
                Content = method.Length == 0 ? UiStrings.WidgetFieldDefault : method,
                Tag = method,
            });
        }
        _connAdvancedMethodBox.SelectedIndex = 0;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connAdvancedMethodBox, "conn-adv-http_method");
        var methodRow = new StackPanel { Spacing = 2, Children = { _connAdvancedMethodBox } };
        _connAdvancedFields["http_method"] = methodRow;
        content.Children.Add(methodRow);

        AddText("http_body", UiStrings.ConnAdvancedBody, "{\"key\": \"value\"}");
        AddText("auth_header", UiStrings.ConnAdvancedAuthHeader, "Authorization");
        AddText("auth_prefix", UiStrings.ConnAdvancedAuthPrefix, "Bearer ");
        _connAdvancedAuthPrefixNoneBox = new ToggleSwitch { Header = UiStrings.ConnAdvancedAuthPrefixNone };
        var prefixNoneRow = new StackPanel { Spacing = 2, Children = { _connAdvancedAuthPrefixNoneBox } };
        _connAdvancedFields["auth_prefix_none"] = prefixNoneRow;
        content.Children.Add(prefixNoneRow);
        AddText("region", UiStrings.ConnAdvancedRegion, "cn-beijing");
        AddText("dsl_path", UiStrings.ConnAdvancedDslPath, "C:\\Beacon\\mapping.yaml");
        AddText("console_credential_ref", UiStrings.ConnAdvancedConsoleRef, "mimo:console");
        AddText("litellm_spend_url", UiStrings.ConnAdvancedLitellmUrl, "http://localhost:4000/spend/logs");
        AddText("console_usage_url", UiStrings.ConnAdvancedConsoleUsageUrl, MiMoUsageProvider.DefaultConsoleUsageUrl);
        AddText("litellm_key_ref", UiStrings.ConnAdvancedLitellmKeyRef, "mimo:litellm");

        _connAdvancedExpander = new Expander { Header = UiStrings.ConnAdvancedHeader, Content = content };
        return _connAdvancedExpander;
    }

    /// <summary>GitHub Device Flow 登录向导（BEACON-OAUTH-001）：申请 device/user code → 浏览器
    /// 授权页 → 轮询 access_token → 自动写 DPAPI（conn:&lt;id&gt; credentialRef，与手粘 PAT 同链路）
    /// + 回填 Id 框（锁定编辑态跳过）。client_id 未配置时给出明确指引。取消/超时干净退出。</summary>
    /// <summary>GitHub Device Flow 登录向导（BEACON-OAUTH-001）：申请 device/user code → 浏览器
    /// 授权页 → 轮询 access_token → 自动写 DPAPI（conn:&lt;id&gt; credentialRef，与手粘 PAT 同链路）。
    /// client_id 未配置时给出明确指引。进行中再点=取消；关窗由 OnClosed 取消。</summary>
    private async Task RunGitHubDeviceFlowAsync()
    {
        if (_deviceFlowCts is not null)
        {
            _deviceFlowCts.Cancel();
            return; // 取消后由 await 处收尾（文案复位在 finally）
        }
        var id = _connIdBox.Text.Trim();
        if (id.Length == 0)
        {
            Feedback(_connFeedback, $"✗ {UiStrings.ConnGitHubNeedId}", error: true);
            return;
        }
        _deviceFlowCts = new CancellationTokenSource();
        var cts = _deviceFlowCts;
        try
        {
            Feedback(_connFeedback, UiStrings.ConnGitHubRequesting, error: false);
            if (_connGitHubLoginButton is { } pending)
            {
                pending.Content = UiStrings.ConnGitHubLoginCancel;
            }
            GitHubDeviceFlowService.DeviceCodeResult code;
            try
            {
                code = await GitHubDeviceFlowService.RequestDeviceCodeAsync(cts.Token);
            }
            catch (Exception exception)
            {
                Feedback(_connFeedback, $"✗ {UiStrings.ConnGitHubFailed(exception.Message)}", error: true);
                return;
            }
            Feedback(_connFeedback, UiStrings.ConnGitHubPrompt(code.VerificationUri, code.UserCode), error: false);
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(code.VerificationUri) { UseShellExecute = true });
            }
            catch (Exception)
            {
                // 打不开浏览器不阻断：用户可手输 verification_uri
            }
            var result = await GitHubDeviceFlowService.PollUntilDoneAsync(code, cts.Token);
            switch (result.State)
            {
                case DeviceFlowState.Succeeded:
                    var token = result.Token!;
                    var credentialRef = $"conn:{id}";
                    // 两份凭据都只进 DPAPI：conn:{id} 存 access token（沿用既有读取链路），
                    // conn:{id}:oauth 存 refresh token + 到期时刻。JSON 配置里仍然只有 credentialRef。
                    await _runtime.Secrets.SetAsync(credentialRef, token.AccessToken);
                    if (token.RefreshToken is { Length: > 0 })
                    {
                        await _runtime.Secrets.SetAsync(GitHubOAuthToken.MetadataRef(credentialRef), GitHubOAuthToken.Serialize(token));
                    }
                    else
                    {
                        await _runtime.Secrets.DeleteAsync(GitHubOAuthToken.MetadataRef(credentialRef));
                    }
                    _deviceFlowCredentialRef = credentialRef;
                    _connTokenBox.Password = token.AccessToken; // 保存连接时按既有链路入柜（Id 已填即直接走 Save）
                    if (string.IsNullOrWhiteSpace(_connEndpointBox.Text))
                    {
                        _connEndpointBox.Text = ConnectionEndpointHint("github");
                    }
                    // 登录成功即落库：否则「选关注仓库」会因连接不存在而报「请先登录」——
                    // 用户刚完成授权却被告知没登录，是典型的非人性化断链。
                    if (await SaveConnectionAsync())
                    {
                        _connIdBox.Text = id; // 保存会重置预填 Id，选定仓库必须认这次登录的连接
                        _lastPrefilledConnectionId = id;
                        Feedback(_connFeedback, token.RefreshToken is { Length: > 0 }
                            ? UiStrings.ConnGitHubSucceeded + " " + UiStrings.ConnGitHubRefreshReady
                            : UiStrings.ConnGitHubSucceeded, error: false);
                        if (_connGitHubReposButton is { } repos)
                        {
                            repos.Visibility = Visibility.Visible;
                        }
                    }
                    break;
                case DeviceFlowState.Denied:
                    Feedback(_connFeedback, $"✗ {UiStrings.ConnGitHubDenied}", error: true);
                    break;
                case DeviceFlowState.Expired:
                    Feedback(_connFeedback, $"✗ {UiStrings.ConnGitHubExpired}", error: true);
                    break;
                default:
                    Feedback(_connFeedback, $"✗ {UiStrings.ConnGitHubFailed(result.ErrorDescription ?? result.State.ToString())}", error: true);
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            Feedback(_connFeedback, UiStrings.ConnGitHubLoginCancel, error: false);
        }
        finally
        {
            cts.Dispose();
            _deviceFlowCts = null;
            _deviceFlowCredentialRef = null; // SaveConnectionAsync 已消费；后续手工保存按 PAT 口径清理元数据
            if (_connGitHubLoginButton is { } button)
            {
                button.Content = UiStrings.ConnGitHubLogin;
            }
        }
    }

    /// <summary>登录后随时选关注仓库（用户令 2026-11-30「登录之后应该随时可以选择关注哪些 repo 的 CI」）：
    /// 拉账号仓库列表 → ContentDialog 多选 → 每个选中仓库 upsert 一个 CI 组件（github.actions.runs，
    /// 默认分支、ci.yml；已存在同 repo 组件跳过不重复建）。</summary>
    private async void PickGitHubRepos()
    {
        var connectionId = _connIdBox.Text.Trim();
        if (connectionId.Length == 0 || _runtime.Config.Connections.All(c => c.Id != connectionId))
        {
            Feedback(_connFeedback, $"✗ {UiStrings.ConnGitHubNeedLogin}", error: true);
            return;
        }
        var connection = _runtime.Config.Connections.First(c => c.Id == connectionId);
        // 短效 token 可能刚好到期：走统一 resolver 静默续期后再拉仓库列表，
        // 否则「登录成功」却提示「请先登录」又是一次断链。
        string? token;
        try
        {
            token = await GitHubOAuthTokenResolver.ResolveAccessTokenAsync(
                connection,
                new ConnectionContext { Secrets = _runtime.Secrets },
                CancellationToken.None);
        }
        catch (ConnectionException exception)
        {
            Feedback(_connFeedback, $"✗ {exception.Message}", error: true);
            return;
        }
        if (token is null)
        {
            Feedback(_connFeedback, $"✗ {UiStrings.ConnGitHubNeedLogin}", error: true);
            return;
        }
        _connGitHubReposButton!.IsEnabled = false;
        try
        {
            var repos = await GitHubDeviceFlowService.ListRecentReposAsync(token, CancellationToken.None);
            var list = new ListView { SelectionMode = ListViewSelectionMode.Multiple, Height = 360 };
            foreach (var repo in repos)
            {
                list.Items.Add(repo);
            }
            UIElement dialogContent = repos.Count == 0
                ? new TextBlock { Text = UiStrings.ConnRepoPickerHint + " " + UiStrings.ConnRepoPickerEmpty, TextWrapping = TextWrapping.Wrap }
                : new StackPanel { Spacing = 8, Children = { new TextBlock { Text = UiStrings.ConnRepoPickerHint, TextWrapping = TextWrapping.Wrap }, list } };
            var dialog = new ContentDialog
            {
                Title = UiStrings.ConnRepoPickerTitle,
                Content = dialogContent,
                PrimaryButtonText = UiStrings.ConnRepoPickerApply,
                CloseButtonText = UiStrings.ConnCancel,
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = _settingsRoot.XamlRoot,
            };
            if (repos.Count == 0)
            {
                dialog.IsPrimaryButtonEnabled = false;
            }
            var picked = await dialog.ShowAsync();
            if (picked == ContentDialogResult.Primary)
            {
                var selected = list.SelectedItems.Cast<string>().ToList();
                var existingRepos = _runtime.Config.Widgets.Where(w => w.Type == GitHubWidgetDescriptors.ActionsRunsType && w.ConnectionId == connectionId)
                    .Select(w => w.Config.GetValueOrDefault("repo", "")).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var added = 0;
                foreach (var repo in selected)
                {
                    if (existingRepos.Contains(repo))
                    {
                        continue;
                    }
                    _runtime.Config.UpsertWidget(new WidgetConfig
                    {
                        Id = $"ci-{connectionId}-{repo.Replace('/', '-')}",
                        Type = GitHubWidgetDescriptors.ActionsRunsType,
                        ConnectionId = connectionId,
                        Config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["repo"] = repo,
                            ["workflow"] = "ci.yml",
                        },
                    });
                    added++;
                }
                Feedback(_connFeedback, $"✓ {UiStrings.ConnRepoPickerAdded(added)}", error: false);
                SettingsApplied?.Invoke();
            }
        }
        catch (Exception exception)
        {
            Feedback(_connFeedback, $"✗ {exception.Message}", error: true);
        }
        finally
        {
            _connGitHubReposButton!.IsEnabled = true;
        }
    }

    /// <summary>保存连接；返回是否落库成功，供 GitHub Device Flow 登录后自动落库判定下一步。</summary>
    private async Task<bool> SaveConnectionAsync()
    {
        var id = _connIdBox.Text.Trim();
        if (id.Length == 0)
        {
            Feedback(_connFeedback, UiStrings.ConnErrNoName, error: true);
            return false;
        }
        if (_editingConnectionId is null && _runtime.Config.Connections.Any(c => c.Id == id))
        {
            Feedback(_connFeedback, UiStrings.ConnErrExists(id), error: true);
            return false;
        }

        var existing = _editingConnectionId is null ? null : _runtime.Config.Connections.FirstOrDefault(c => c.Id == _editingConnectionId);
        var credentialRef = existing?.CredentialRef;
        var token = _connTokenBox.Password;
        if (token.Length > 0)
        {
            credentialRef = $"conn:{id}";
            try
            {
                await _runtime.Secrets.SetAsync(credentialRef, token);
                if (_deviceFlowCredentialRef != credentialRef)
                {
                    // 手工 PAT 没有 refresh token：清掉旧的 OAuth 元数据，避免自动刷新拿
                    // 过期 refresh token 覆盖用户刚录入的 PAT（BEACON-OAUTH-002）。
                    await _runtime.Secrets.DeleteAsync(GitHubOAuthToken.MetadataRef(credentialRef));
                }
            }
            catch (Exception exception)
            {
                Feedback(_connFeedback, UiStrings.ConnErrSecretWrite(exception.Message), error: true);
                return false;
            }
        }

        var connection = new ConnectionConfig
        {
            Id = id,
            Type = SelectedConnectionType(_connTypeBox) ?? "github",
            Endpoint = string.IsNullOrWhiteSpace(_connEndpointBox.Text) ? null : _connEndpointBox.Text.Trim(),
            CredentialRef = credentialRef,
            Enabled = existing?.Enabled ?? true, // 编辑保留启停状态
            Settings = MergeConnectionSettings(existing, CollectConnectionSettingEdits()), // 可见高级键按表单写，其余原样保留
        };
        if (_connConsoleBox is { } console && console.Password.Trim().Length > 0)
        {
            // 控制台 Cookie 是登录态凭据：只进 DPAPI，写入连接实际使用的 console_credential_ref（与推理 Key 分开两格）
            try
            {
                await _runtime.Secrets.SetAsync(CurrentMiMoConsoleCredentialRef(), console.Password.Trim());
            }
            catch (Exception exception)
            {
                Feedback(_connFeedback, UiStrings.ConnErrConsoleWrite(exception.Message), error: true);
                return false;
            }
        }
        _runtime.Config.UpsertConnection(connection);
        // ③ 修复（BEACON-FIX-1126）：端点/密钥改动「必须重启才生效」——Provider 每拍现读 config
        // 无缓存，但组件组循环停在退避/长周期档时新值要睡到下个节拍才被取用（workflow 档 10 分钟、
        // 退避段 30s+）。复订唤醒与启用开关同口径：打断当前段，下一拍立即按新值拉取。
        _runtime.Host.KickConnection(id);
        _connectionTestStates[id] = ("saved", ""); // 改动后旧测试结论失效，回「待验证」——保存不等于验证通过
        ResetConnectionEditor();
        RebuildConnections();
        RefreshWidgetConnectionOptions(); // 保存连接后必须刷组件向导下拉——否则新建连接不出现在可选列表（用户实测「下拉空白」根因）
        Feedback(_connFeedback, $"{UiStrings.ConnSaved(id)} {UiStrings.ConnSavedNext}", error: false);
        SettingsApplied?.Invoke();
        return true;
    }

    /// <summary>生成该类型的唯一连接 Id：默认名（ConnectionIdHint）+ 重名 -2/-3 递增；预填输入框，不改即用。</summary>
    private string PrefillConnectionId(string? lockType)
    {
        var seed = ConnectionIdHint(lockType ?? SelectedConnectionType(_connTypeBox) ?? "github");
        var id = seed;
        for (var suffix = 2; _runtime.Config.Connections.Any(c => c.Id == id); suffix++)
        {
            id = $"{seed}-{suffix}";
        }
        _lastPrefilledConnectionId = id;
        return id;
    }

    /// <summary>类型切换时仅当 Id 框未被用户改过（空或仍是上次预填值）才重预填，不覆盖用户输入。</summary>
    private void PrefillConnectionIdIfUntouched()
    {
        if (!_connIdBox.IsEnabled)
        {
            return; // 编辑已有连接（Id 锁定）
        }
        var current = _connIdBox.Text.Trim();
        if (current.Length == 0 || current == _lastPrefilledConnectionId)
        {
            _connIdBox.Text = PrefillConnectionId(null);
        }
    }

    private static string ConnectionIdHint(string? lockType) => lockType switch
    {
        "github" => "github-main",
        "jenkins" => "jenkins-main",
        "bigmodel" => "zhipu",
        "ark" => "ark-main",
        "claude" => "claude-local",
        "machine" => "machine-local",
        "herald" => "herald-local",
        "kimi" => "kimi",
        "moonshot" => "moonshot-main",
        "deepseek" => "deepseek",
        "mimo" => "mimo-main",
        "qwen" => "qwen-main",
        "sensenova" => "sensenova-main",
        "codex" => "codex-local",
        "copilot" => "copilot-main",
        "opencode" => "opencode-main",
        "http" => "ci-local",
        _ => "github-main",
    };

    /// <summary>Endpoint 框头按类型定制（conn.endpoint.{type}，未登记类型退默认句）。长句下沉为控件下方说明。</summary>
    private static string ConnectionEndpointHeader(string? lockType) => UiStrings.ConnEndpointHeaderText(lockType);

    /// <summary>Endpoint 短框头：框上方只留字段名，长说明放框下方，避免窄列换行成三行。</summary>
    private static string ConnectionEndpointShortLabel(string? lockType) => lockType switch
    {
        "claude" or "codex" => "会话目录",
        "machine" => "Endpoint（可留空）",
        "jenkins" or "herald" or "http" => "Endpoint（必填）",
        _ => "Endpoint（可空）",
    };

    private static string ConnectionEndpointHint(string? lockType) => lockType switch
    {
        "bigmodel" => "https://open.bigmodel.cn/api/monitor/usage/quota/limit",
        "ark" => "https://open.volcengineapi.com/",
        "jenkins" => "https://jenkins.example.com",
        "claude" => "C:\\Users\\me\\.claude\\projects",
        "kimi" => "https://api.kimi.com/coding/v1/usages",
        "moonshot" => "https://api.moonshot.cn/v1/users/me/balance",
        "deepseek" => "https://api.deepseek.com/user/balance",
        "mimo" => "https://token-plan-cn.xiaomimimo.com/v1",
        "qwen" => "https://token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1",
        "sensenova" => "https://platform.sensenova.cn/lite/console/v1/tokenplan/pool-usage",
        "codex" => "C:\\Users\\me\\.codex\\sessions",
        "copilot" => "https://api.github.com/copilot_internal/user",
        "opencode" => "https://opencode.ai/console/api/v2/budgets/members",
        "http" => "http://192.168.1.10:8080/api/status",
        _ => "https://api.github.com",
    };

    /// <summary>Token 框头按类型定制（conn.token.{type}，未登记类型退默认句）。长句下沉为控件下方说明。</summary>
    private static string ConnectionTokenHeader(string? lockType) => UiStrings.ConnTokenHeaderText(lockType);

    /// <summary>Token 短框头：区分 API Key / PAT / user:apiToken / 无需，避免长句在框头换行。</summary>
    private static string ConnectionTokenShortLabel(string? lockType) => lockType switch
    {
        "github" or "copilot" => "PAT 访问令牌",
        "jenkins" => "user:apiToken",
        "ark" => "AccessKey:SecretKey",
        "claude" or "machine" or "codex" => "无需凭据（留空）",
        "sensenova" => "控制台 JWT",
        "kimi" => "API Key / Cookie",
        "mimo" => "API Key（仅模型调用）",
        _ => "API Key",
    };

    private void ResetConnectionEditor()
    {
        _editingConnectionId = null;
        _connSaveButton.Content = UiStrings.ConnSave;
        _connIdBox.IsEnabled = true;
        _connIdBox.Text = PrefillConnectionId(null);
        _connEndpointBox.Text = "";
        if (_connUsageBox is { } usage)
        {
            usage.Text = "";
        }
        if (_connConsoleBox is { } console)
        {
            console.Password = "";
            console.PlaceholderText = UiStrings.ConnConsoleCookiePlaceholder;
        }
        _connTokenBox.Password = "";
        _connTokenBox.PlaceholderText = "";
        foreach (var box in _connAdvancedBoxes.Values)
        {
            box.Text = "";
        }
        if (_connAdvancedMethodBox is { } method)
        {
            method.SelectedIndex = 0;
        }
        if (_connAdvancedAuthPrefixNoneBox is { } none)
        {
            none.IsOn = false;
        }
        if (_connAdvancedExpander is { } advanced)
        {
            advanced.IsExpanded = false;
        }
    }

    /// <summary>连接表单辅助框显隐：用量端点框给 qwen/mimo；控制台 Cookie 框给 mimo；高级键按 Provider 实际读取面显隐。</summary>
    private void SyncUsageBoxVisibility()
    {
        var type = SelectedConnectionType(_connTypeBox);
        if (_connUsageBox is { } box)
        {
            // qwen 官方额度口未开放走网关；mimo 档③本机计数也读 usage_endpoint。
            box.Visibility = type is "qwen" or "mimo" ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_connConsoleBox is { } console)
        {
            console.Visibility = type == "mimo" ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_connGitHubLoginButton is { } login)
        {
            login.Visibility = type == "github" ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_connGitHubReposButton is { } repos)
        {
            repos.Visibility = type == "github" ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_connMimoLoginButton is { } mimo)
        {
            mimo.Visibility = type == "mimo" ? Visibility.Visible : Visibility.Collapsed;
        }

        // 高级区按当前类型显隐，避免用户给 github 连接误填 ark 的区域或 mimo 的网关键。
        var usesHttpEndpoint = type is "ark" or "bigmodel" or "copilot" or "deepseek" or "herald" or "http"
            or "jenkins" or "kimi" or "mimo" or "moonshot" or "opencode" or "qwen" or "sensenova";
        var isMimo = type == "mimo";
        foreach (var (key, field) in _connAdvancedFields)
        {
            var visible = key switch
            {
                "http_method" or "http_body" or "auth_header" or "auth_prefix" or "auth_prefix_none" => usesHttpEndpoint,
                "region" => type == "ark",
                "console_credential_ref" or "litellm_spend_url" or "console_usage_url" or "litellm_key_ref" => isMimo,
                _ => true, // dsl_path 对所有连接类型都有意义
            };
            field.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>连接 Settings 落盘：只对当前类型可见的键写增删；未暴露的键原样保留。
    /// edits 中 null=移除该键（留空即用默认），空串=显式置空（如 auth_prefix 无前缀）。</summary>
    private static Dictionary<string, string> MergeConnectionSettings(
        ConnectionConfig? existing,
        IReadOnlyDictionary<string, string?> edits)
    {
        var settings = existing?.Settings is { } keep
            ? new Dictionary<string, string>(keep, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in edits)
        {
            if (value is null)
            {
                settings.Remove(key);
            }
            else
            {
                settings[key] = value;
            }
        }
        return settings;
    }

    /// <summary>把高级折叠区当前可见的输入收成 edits；空框=移除键，保留提供方默认。</summary>
    private Dictionary<string, string?> CollectConnectionSettingEdits()
    {
        var edits = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (_connUsageBox is { } usage && usage.Visibility == Visibility.Visible)
        {
            edits["usage_endpoint"] = NullIfBlank(usage.Text);
        }
        foreach (var (key, field) in _connAdvancedFields)
        {
            if (field.Visibility != Visibility.Visible)
            {
                continue;
            }
            if (key == "http_method")
            {
                edits[key] = SelectedConnectionMethod(_connAdvancedMethodBox);
            }
            else if (key == "auth_prefix_none")
            {
                edits["auth_prefix"] = _connAdvancedAuthPrefixNoneBox?.IsOn == true ? "" : null;
            }
            else if (_connAdvancedBoxes.TryGetValue(key, out var box))
            {
                edits[key] = NullIfBlank(box.Text);
            }
        }
        // 显式前缀优先于「无前缀」开关；开关开着时不让残留文本把它覆盖掉。
        if (_connAdvancedBoxes.TryGetValue("auth_prefix", out var prefixBox)
            && _connAdvancedAuthPrefixNoneBox?.IsOn != true
            && NullIfBlank(prefixBox.Text) is { } prefix)
        {
            edits["auth_prefix"] = prefix;
        }
        return edits;
    }

    private static string? NullIfBlank(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text!.Trim();

    private static string? SelectedConnectionMethod(ComboBox? box)
        => box?.SelectedItem is ComboBoxItem { Tag: { } tag } && tag.ToString() is { Length: > 0 } method
            ? method
            : null;

    private void RebuildConnections()
    {
        if (_connectionList is null)
        {
            return; // 常规/外观/高级页无连接区
        }
        _connectionList.Children.Clear();
        _connectionStateLabels.Clear(); // SET-UX-09：行重建后旧 chip 引用作废
        foreach (var connection in _runtime.Config.Connections.Where(c => _scopeType is null || c.Type == _scopeType))
        {
            _connectionList.Children.Add(MakeConnectionRow(connection));
        }
        if (!_runtime.Config.Connections.Any(c => _scopeType is null || c.Type == _scopeType))
        {
            _connectionList.Children.Add(Hint(_scopeType is { } type ? ProviderEmptyHint(type) : UiStrings.ConnEmpty));
        }
        SyncModuleToggles();
    }

    /// <summary>左目录的模块开关与连接实际启停对齐（行内开关改动后回写）。</summary>
    private void SyncModuleToggles()
    {
        if (_moduleToggles.Count == 0)
        {
            return;
        }
        _syncingToggles = true;
        try
        {
            foreach (var (type, toggle) in _moduleToggles)
            {
                toggle.IsOn = TypeEnabled(type);
            }
        }
        finally
        {
            _syncingToggles = false;
        }
    }

    private UIElement MakeConnectionRow(ConnectionConfig connection)
    {
        var label = new TextBlock
        {
            Text = $"{connection.Id}{(connection.CredentialRef is null ? UiStrings.ConnRowNoCredential : UiStrings.ConnRowCredentialSaved)}{(connection.Enabled ? "" : UiStrings.ConnRowDisabled)}",
            FontSize = DesignTokens.FontSubtitle,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // SET-UX-09：行内状态 chip（会话级测试结论：待验证/通过/降级/失败）——接入状态一眼可辨
        var stateChip = new TextBlock { FontSize = DesignTokens.FontFootnote, VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(stateChip, $"conn-state-{connection.Id}");
        _connectionStateLabels[connection.Id] = stateChip;
        ApplyConnectionStateChip(connection);

        // 单连接启停（Enabled 是 init-only：with 表达式替换后落库）
        var enabledToggle = new ToggleSwitch
        {
            IsOn = connection.Enabled,
            OnContent = "",
            OffContent = "",
            Margin = new Thickness(DesignTokens.RowInline, 0, 0, 0), // SET-UX-ROW-1：与模块行开关同口径
            MinWidth = 44, // DATASRC-001 病灶①同款（模块行列级实证）：WinUI ToggleSwitch 默认 MinWidth=154，Width 压不过
            Width = 44, //   MinWidth，Auto 开关列实占 162 挤瘪文字列触发截断；MinWidth 一并钳到 44 后列恒 52
            VerticalAlignment = VerticalAlignment.Center,
        };
        // UIA 取证/CI 入口（行 193 订阅重建链）：与 pin-toggle 同口径（ToggleSwitch 自带 peer）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(enabledToggle, $"conn-toggle-{connection.Id}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabledToggle, UiStrings.ConnRowToggleName(connection.Id)); // SET-UX-11 读屏名：On/OffContent 均为空时读屏播报靠它（ux11 取证同模块开关匿名）
        enabledToggle.Toggled += (_, _) =>
        {
            // Enabled init-only（class 非 record）：重建替换落库
            _runtime.Config.UpsertConnection(new ConnectionConfig
            {
                Id = connection.Id,
                Type = connection.Type,
                Endpoint = connection.Endpoint,
                CredentialRef = connection.CredentialRef,
                Enabled = enabledToggle.IsOn,
                Settings = connection.Settings,
            });
            if (!enabledToggle.IsOn)
            {
                // 停用即失活关联组件（不留旧灯），再重建列表
                _runtime.InvalidateWidgets(_runtime.Config.Widgets.Where(w => w.ConnectionId == connection.Id).Select(w => w.Id));
            }
            else
            {
                // 复订唤醒（run 43134760840 AB2 实证）：打断停用期积累的 skip 退避段，恢复刷新立即一拍
                _runtime.Host.KickConnection(connection.Id);
            }
            RebuildConnections();
            RebuildWidgets();
            RefreshWidgetConnectionOptions(); // 停用连接后下拉同步移除，启用后恢复
            PinsChanged?.Invoke(); // 2026-10-09 修:连接停用/启用同样要重建 L0(悬浮窗/宿主)——与模块开关同口径
        };

        var test = new Button { Content = UiStrings.ConnTest };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(test, $"test-{connection.Id}"); // UIA 取证：点测试截反馈
        test.Click += async (_, _) => await TestConnectionAsync(connection);
        var edit = new Button { Content = UiStrings.ConnEdit };
        edit.Click += (_, _) =>
        {
            _editingConnectionId = connection.Id;
            _connSaveButton.Content = UiStrings.ConnUpdate;
            _connIdBox.Text = connection.Id;
            _connIdBox.IsEnabled = false;
            _connEndpointBox.Text = connection.Endpoint ?? "";
            if (SelectedConnectionType(_connTypeBox) != connection.Type)
            {
                var typeIndex = IndexOfTag(_connTypeBox, connection.Type);
                if (typeIndex >= 0)
                {
                    _connTypeBox.SelectedIndex = typeIndex; // 表单框头/用量框显隐随类型切换（编辑连接带出真实类型）
                }
            }
            if (_connUsageBox is { } usage)
            {
                usage.Text = connection.Settings.GetValueOrDefault("usage_endpoint") ?? "";
            }
            if (_connConsoleBox is { } console && connection.Type == "mimo")
            {
                console.Password = "";
                console.PlaceholderText = UiStrings.ConnSavedKeepPlaceholder; // cookie 在 DPAPI，读不回明文——只提示不变
            }
            _connTokenBox.Password = "";
            _connTokenBox.PlaceholderText = UiStrings.ConnSavedKeepPlaceholder;
            foreach (var (key, box) in _connAdvancedBoxes)
            {
                box.Text = connection.Settings.GetValueOrDefault(key) ?? "";
            }
            if (_connAdvancedMethodBox is { } method)
            {
                var methodIndex = IndexOfTag(method, connection.Settings.GetValueOrDefault("http_method"));
                method.SelectedIndex = methodIndex >= 0 ? methodIndex : 0;
            }
            if (_connAdvancedAuthPrefixNoneBox is { } none)
            {
                none.IsOn = connection.Settings.TryGetValue("auth_prefix", out var configuredPrefix) && configuredPrefix.Length == 0;
            }
        };
        var delete = new Button { Content = UiStrings.CommonDelete };
        delete.Click += (_, _) =>
        {
            _runtime.InvalidateWidgets(_runtime.Config.Widgets.Where(w => w.ConnectionId == connection.Id).Select(w => w.Id));
            _runtime.Config.RemoveConnection(connection.Id);
            _connectionTestStates.Remove(connection.Id); // SET-UX-09：连接没了，会话结论一并清
            RebuildConnections();
            RefreshSourceRecommend(); // 推荐区随连接集合重组（SET-UX-09）
            RebuildWidgets(); // ConnectionId 失联的组件如实展示
            RefreshWidgetConnectionOptions(); // 删除连接后下拉同步移除
            PinsChanged?.Invoke();
        };

        // SET-UX-ROW-1：行容器改 Grid（* 文字 / Auto 开关 / Auto 按钮组）。横向 StackPanel 不约束子项
        // 宽度——连接 id 长时把开关与按钮挤出可视区；开关列与按钮列都是 Auto 且宽度恒定，整列开关
        // 右缘同一直线。文字与状态 chip 再分一层：label 必须在星号列里才真正出省略号，chip 右贴星列
        // 不随 id 长短漂移（chip 与 label 同列横排会一起被无约束的 StackPanel 带着伸长）。
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var textColumn = new Grid();
        textColumn.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        textColumn.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(stateChip, 1);
        textColumn.Children.Add(label);
        textColumn.Children.Add(stateChip);
        Grid.SetColumn(textColumn, 0);
        row.Children.Add(textColumn);
        Grid.SetColumn(enabledToggle, 1);
        row.Children.Add(enabledToggle);
        Grid.SetColumn(test, 2);
        row.Children.Add(test);
        Grid.SetColumn(edit, 3);
        row.Children.Add(edit);
        Grid.SetColumn(delete, 4);
        row.Children.Add(delete);
        return row;
    }

    /// <summary>测试明细加语言对应的冒号前缀（chip 与反馈共用）；空明细不加分隔符。</summary>
    private static string ConnDetail(string? detail) => string.IsNullOrEmpty(detail) ? "" : UiStrings.ConnDetailSep + detail;

    /// <summary>SET-UX-09：连接状态 chip 文案与颜色（会话级测试结论；未测过=「已保存 · 待验证」琥珀）。</summary>
    private void ApplyConnectionStateChip(ConnectionConfig connection)
    {
        if (!_connectionStateLabels.TryGetValue(connection.Id, out var chip))
        {
            return;
        }
        var (state, detail) = _connectionTestStates.GetValueOrDefault(connection.Id, ("saved", ""));
        chip.Text = state switch
        {
            "ok" => UiStrings.ConnStateOk,
            "degraded" => UiStrings.ConnStateDegraded(detail),
            "failed" => UiStrings.ConnStateFailed(detail),
            _ => UiStrings.ConnStateSaved,
        };
        chip.Foreground = new SolidColorBrush(state switch
        {
            "ok" => SeverityPalette.Rgb(255, 63, 185, 80), // 绿（HTTP 品牌绿同源）
            "failed" => SeverityPalette.Rgb(255, 248, 81, 73), // 红（Feedback error 同源）
            _ => SeverityPalette.Rgb(255, 245, 158, 11), // 琥珀（待验证/降级）
        });
    }

    /// <summary>MiMo 控制台 Cookie 的 SecretStore 引用：与 Provider 读取同口径。
    /// 高级表单可见时以表单为准（清空=回默认）；否则沿用已保存连接的自定义引用；都没有才用默认。</summary>
    private string CurrentMiMoConsoleCredentialRef()
    {
        if (_connAdvancedBoxes.TryGetValue("console_credential_ref", out var box)
            && box.Visibility == Visibility.Visible)
        {
            return string.IsNullOrWhiteSpace(box.Text)
                ? MiMoUsageProvider.DefaultConsoleCredentialRef
                : box.Text.Trim();
        }
        if (_editingConnectionId is { } editingId)
        {
            var existing = _runtime.Config.Connections.FirstOrDefault(c => c.Id == editingId);
            if (existing is not null
                && existing.Settings.TryGetValue("console_credential_ref", out var saved)
                && !string.IsNullOrWhiteSpace(saved))
            {
                return saved.Trim();
            }
        }
        return MiMoUsageProvider.DefaultConsoleCredentialRef;
    }

    /// <summary>Cookie 抓取成功后立即收尾：作废旧测试结论、打断退避、刷新列表与推荐区，
    /// 不再让用户抓完 Cookie 还要等下个轮询节拍才知道有没有生效。</summary>
    private void OnMimoCookieCaptured()
    {
        var connections = _runtime.Config.Connections.Where(c => c.Type == "mimo").ToList();
        foreach (var connection in connections)
        {
            _runtime.Host.KickConnection(connection.Id);
            _connectionTestStates[connection.Id] = ("saved", "");
        }
        RebuildConnections();
        RefreshSourceRecommend();
        Feedback(_connFeedback, connections.Count == 0
            ? UiStrings.ConnMimoSavedHint
            : UiStrings.ConnMimoLoginSucceeded, error: false);
    }

    private const string HeraldFeedTokenRef = "herald:feed";

    /// <summary>Herald 私密 feed 令牌入口：token 只进 DPAPI，组件配置里只留引用名（默认 herald:feed）。</summary>
    private UIElement BuildHeraldFeedTokenSection()
    {
        _heraldFeedTokenBox = new PasswordBox
        {
            Header = UiStrings.ConnHeraldFeedToken,
            PlaceholderText = UiStrings.ConnSavedKeepPlaceholder,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_heraldFeedTokenBox, "conn-herald-feed-token");
        var save = new Button { Content = UiStrings.ConnSave };
        save.Click += async (_, _) => await SaveHeraldFeedTokenAsync();
        var form = new StackPanel { Spacing = 8 };
        form.Children.Add(_heraldFeedTokenBox);
        form.Children.Add(FieldHint(UiStrings.ConnHeraldFeedTokenHint));
        form.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { save },
        });
        return Card(form, 14);
    }

    private async Task SaveHeraldFeedTokenAsync()
    {
        var token = _heraldFeedTokenBox?.Password.Trim() ?? "";
        if (token.Length == 0)
        {
            Feedback(_connFeedback, UiStrings.ConnHeraldFeedTokenNeed, error: true);
            return;
        }
        try
        {
            await _runtime.Secrets.SetAsync(HeraldFeedTokenRef, token);
        }
        catch (Exception exception)
        {
            Feedback(_connFeedback, UiStrings.ConnErrSecretWrite(exception.Message), error: true);
            return;
        }
        // 凭据换了就打断退避；使用默认引用名的 feed 组件立即重拉
        var feedIds = _runtime.Config.Widgets
            .Where(w => w.Type == "herald.feed" && string.IsNullOrWhiteSpace(w.Config.GetValueOrDefault("feed_token_ref")))
            .Select(w => w.Id).ToList();
        foreach (var connection in _runtime.Config.Connections.Where(c => c.Type == "herald"))
        {
            _runtime.Host.KickConnection(connection.Id);
        }
        if (feedIds.Count > 0)
        {
            _runtime.ReloadWidgets(feedIds);
        }
        _heraldFeedTokenBox!.Password = "";
        Feedback(_connFeedback, UiStrings.ConnHeraldFeedTokenSaved, error: false);
        RefreshProviderSteps();
        SettingsApplied?.Invoke();
    }

    private async Task TestConnectionAsync(ConnectionConfig connection)
    {
        if (!_runtime.ConnectionProviders.TryGetValue(connection.Type, out var provider))
        {
            Feedback(_connFeedback, UiStrings.ConnTestNoProvider(connection.Type), error: true);
            return;
        }
        try
        {
            var result = await provider.TestAsync(connection, new ConnectionContext { Secrets = _runtime.Secrets }, CancellationToken.None);
            var health = result.Health;
            // Detail 原样透出：通用文案（「降级（限流等）」）吞掉真实原因（凭据格式/4xx 响应体/响应结构），
            // 用户无法判断「明明连上了却报降级」是哪一环——真实原因必须可见（2026-10-09 用户实测反馈）
            var detail = ConnDetail(result.Detail);
            // SET-UX-09：会话状态落账（行内 chip 即时刷新 + 推荐区随结论重组）
            _connectionTestStates[connection.Id] = health switch
            {
                ConnectionHealthState.Healthy => ("ok", ""),
                ConnectionHealthState.Degraded => ("degraded", detail),
                _ => ("failed", detail),
            };
            ApplyConnectionStateChip(connection);
            RefreshSourceRecommend();
            Feedback(_connFeedback, health switch
            {
                ConnectionHealthState.Healthy => UiStrings.ConnTestOk(connection.Id),
                ConnectionHealthState.Degraded => UiStrings.ConnTestDegraded(connection.Id, detail),
                ConnectionHealthState.Offline => UiStrings.ConnTestOffline(connection.Id, detail),
                ConnectionHealthState.Unauthorized => UiStrings.ConnTestUnauthorized(connection.Id, detail),
                _ => UiStrings.ConnTestUnknown(connection.Id, detail),
            }, error: health is not ConnectionHealthState.Healthy and not ConnectionHealthState.Degraded);
        }
        catch (Exception exception)
        {
            _connectionTestStates[connection.Id] = ("failed", ConnDetail(exception.Message));
            ApplyConnectionStateChip(connection);
            RefreshSourceRecommend();
            Feedback(_connFeedback, UiStrings.ConnTestFailed(exception.Message), error: true);
        }
    }
}
