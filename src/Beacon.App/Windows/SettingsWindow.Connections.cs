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

    /// <summary>连接表单。lockType 非空 = Provider 模块页（类型锁定，凭证/端点提示按类型定制）。</summary>
    private UIElement BuildConnectionEditor(string? lockType)
    {
        _connTypeBox = new ComboBox { Header = "类型", Width = 160, IsEnabled = lockType is null };
        IEnumerable<string> types = lockType is { } locked ? [locked] : _runtime.ConnectionProviders.Keys;
        foreach (var type in types)
        {
            _connTypeBox.Items.Add(type);
        }
        if (_connTypeBox.Items.Count > 0)
        {
            _connTypeBox.SelectedIndex = 0;
        }
        _connIdBox = new TextBox { Header = "名称（唯一 Id）", Width = 200, PlaceholderText = ConnectionIdHint(lockType) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connIdBox, "conn-id-box"); // UIA 取证：save-flow 驱动
        _connIdBox.Text = PrefillConnectionId(lockType); // 预填唯一 Id：不改即用，改了以用户为准（不再强制手填）
        _connTypeBox.SelectionChanged += (_, _) => PrefillConnectionIdIfUntouched();
        _connTypeBox.SelectionChanged += (_, _) => SyncUsageBoxVisibility();
        _connEndpointBox = new TextBox { Header = ConnectionEndpointHeader(lockType), Width = 280, PlaceholderText = ConnectionEndpointHint(lockType) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connEndpointBox, "conn-endpoint-box");
        _connUsageBox = new TextBox
        {
            Header = "用量端点（可空 = 显示模型目录，官方额度口未开放）",
            Width = 280,
            PlaceholderText = "https://…/usage（GET + Bearer；响应含 percent/reset 即出额度卡）",
            Visibility = Visibility.Collapsed,
        };
        _connTokenBox = new PasswordBox { Header = ConnectionTokenHeader(lockType), Width = 280 };
        _connConsoleBox = new PasswordBox
        {
            Header = "控制台 Cookie（可选，录了组件才显示套餐用量）",
            Width = 280,
            PlaceholderText = "浏览器 F12 → 应用 → Cookies → api-platform_ph 的值",
            Visibility = Visibility.Collapsed,
        };
        _connGitHubLoginButton = new Button { Content = UiStrings.ConnGitHubLogin, Visibility = Visibility.Collapsed };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connGitHubLoginButton, "conn-github-login-button");
        _connGitHubLoginButton.Click += async (_, _) => await RunGitHubDeviceFlowAsync();
        _connGitHubReposButton = new Button { Content = UiStrings.ConnGitHubRepos, Visibility = Visibility.Collapsed };
        _connGitHubReposButton.Click += (_, _) => PickGitHubRepos();
        _connMimoLoginButton = new Button { Content = UiStrings.ConnMimoLogin, Visibility = Visibility.Collapsed };
        _connMimoLoginButton.Click += (_, _) => new MiMoCookieCaptureWindow(_runtime.Secrets, (message, error) => Feedback(_connFeedback, message, error)).Show();

        var gitHubRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        gitHubRow.Children.Add(_connGitHubLoginButton);
        gitHubRow.Children.Add(_connGitHubReposButton);

        _connSaveButton = new Button { Content = "保存连接" };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connSaveButton, "conn-save-button");
        _connSaveButton.Click += async (_, _) => await SaveConnectionAsync();
        var cancel = new Button { Content = "取消编辑" };
        cancel.Click += (_, _) => ResetConnectionEditor();

        var form = new StackPanel { Spacing = 8, Padding = new Thickness(0, 4, 0, 0) };
        form.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _connTypeBox, _connIdBox } });
        form.Children.Add(_connEndpointBox);
        form.Children.Add(_connUsageBox);
        form.Children.Add(_connTokenBox);
        form.Children.Add(_connConsoleBox);
        form.Children.Add(gitHubRow);
        form.Children.Add(_connMimoLoginButton);
        SyncUsageBoxVisibility();
        // 病灶 E（BEACON-FIX-1126）：保存/取消贴 form 底部、右对齐——WinUI 惯例主操作居右
        // （「保存连接」最右，「取消编辑」在其左），长表单编辑完不再回找顶部
        form.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DesignTokens.RowInline,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { cancel, _connSaveButton },
        });
        return new Border
        {
            Padding = new Thickness(10),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(SeverityPalette.Rgb(30, 31, 38, 40)),
            Child = form,
        };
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
                    var credentialRef = $"conn:{id}";
                    await _runtime.Secrets.SetAsync(credentialRef, result.AccessToken!);
                    _connTokenBox.Password = result.AccessToken!; // 保存连接时按既有链路入柜（Id 已填即直接走 Save）
                    Feedback(_connFeedback, UiStrings.ConnGitHubSucceeded, error: false);
                    if (_connGitHubReposButton is { } repos)
                    {
                        repos.Visibility = Visibility.Visible;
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
        var credentialRef = _runtime.Config.Connections.First(c => c.Id == connectionId).CredentialRef;
        var token = credentialRef is null ? null : await _runtime.Secrets.GetAsync(credentialRef!);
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

    private async Task SaveConnectionAsync()
    {
        var id = _connIdBox.Text.Trim();
        if (id.Length == 0)
        {
            Feedback(_connFeedback, "✗ 请填写连接名称。", error: true);
            return;
        }
        if (_editingConnectionId is null && _runtime.Config.Connections.Any(c => c.Id == id))
        {
            Feedback(_connFeedback, $"✗ 连接 {id} 已存在。", error: true);
            return;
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
            }
            catch (Exception exception)
            {
                Feedback(_connFeedback, $"✗ 密钥写入失败：{exception.Message}", error: true);
                return;
            }
        }

        var connection = new ConnectionConfig
        {
            Id = id,
            Type = SelectedString(_connTypeBox) ?? "github",
            Endpoint = string.IsNullOrWhiteSpace(_connEndpointBox.Text) ? null : _connEndpointBox.Text.Trim(),
            CredentialRef = credentialRef,
            Enabled = existing?.Enabled ?? true, // 编辑保留启停状态
            Settings = MergeConnectionSettings(existing, _connUsageBox?.Text.Trim()), // 保留 auth_header 等高级项 + usage_endpoint
        };
        if (_connConsoleBox is { } console && console.Password.Trim().Length > 0)
        {
            // 控制台 Cookie 是登录态凭据：只进 DPAPI（ref 默认 mimo:console，与推理 Key 分开两格）
            try
            {
                await _runtime.Secrets.SetAsync(MiMoUsageProvider.DefaultConsoleCredentialRef, console.Password.Trim());
            }
            catch (Exception exception)
            {
                Feedback(_connFeedback, $"✗ 控制台 Cookie 写入失败：{exception.Message}", error: true);
                return;
            }
        }
        _runtime.Config.UpsertConnection(connection);
        // ③ 修复（BEACON-FIX-1126）：端点/密钥改动「必须重启才生效」——Provider 每拍现读 config
        // 无缓存，但组件组循环停在退避/长周期档时新值要睡到下个节拍才被取用（workflow 档 10 分钟、
        // 退避段 30s+）。复订唤醒与启用开关同口径：打断当前段，下一拍立即按新值拉取。
        _runtime.Host.KickConnection(id);
        _connectionTestStates[id] = ("saved", ""); // SET-UX-09：改动后旧测试结论失效，回「待验证」
        ResetConnectionEditor();
        RebuildConnections();
        RefreshWidgetConnectionOptions(); // 保存连接后必须刷组件向导下拉——否则新建连接不出现在可选列表（用户实测「下拉空白」根因）
        Feedback(_connFeedback, $"✓ 连接 {id} 已保存。", error: false);
        SettingsApplied?.Invoke();
    }

    /// <summary>生成该类型的唯一连接 Id：默认名（ConnectionIdHint）+ 重名 -2/-3 递增；预填输入框，不改即用。</summary>
    private string PrefillConnectionId(string? lockType)
    {
        var seed = ConnectionIdHint(lockType ?? SelectedString(_connTypeBox) ?? "github");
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

    private static string ConnectionEndpointHeader(string? lockType) => lockType switch
    {
        "bigmodel" => "Endpoint（可空 = 官方监控接口；Z.AI 填国际站地址）",
        "ark" => "Endpoint（可空 = 官方网关 open.volcengineapi.com，一般不用改）",
        "jenkins" => "Endpoint（必填 = Jenkins 实例基址，如 https://jenkins.example.com）",
        "claude" => "会话目录（可空 = 默认 ~/.claude/projects）",
        "machine" => "无需 Endpoint（本机数据，留空）",
        "herald" => "Endpoint（必填 = Herald 基址，如 http://127.0.0.1:8080）",
        "kimi" => "Endpoint（可空 = 官方用量接口）",
        "moonshot" => "Endpoint（可空 = 官方余额接口 api.moonshot.cn/v1/users/me/balance）",
        "deepseek" => "Endpoint（可空 = 官方余额接口）",
        "mimo" => "Endpoint（可空 = 推理域 token-plan-cn.xiaomimimo.com/v1）",
        "qwen" => "Endpoint（可空 = 百炼兼容口 token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1）",
        "sensenova" => "Endpoint（可空 = 官方积分池接口）",
        "codex" => "会话目录（可空 = 默认 ~/.codex/sessions）",
        "copilot" => "Endpoint（可空 = 官方配额端点 copilot_internal/user）",
        "opencode" => "Endpoint（可空 = 官方 Console Budgets 接口）",
        "http" => "Endpoint（必填，如局域网打包工具地址）",
        _ => "Endpoint（可空 = 官方 API）",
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

    private static string ConnectionTokenHeader(string? lockType) => lockType switch
    {
        "github" => "PAT（只写 DPAPI，JSON 仅存引用）",
        "jenkins" => "user:apiToken（可空 = 匿名读；Manage Jenkins → Users → API Token 创建，只写 DPAPI）",
        "bigmodel" => "API Key（只写 DPAPI；监控接口裸 Key 直传）",
        "ark" => "AccessKey:SecretKey（冒号分隔一次粘贴，只进 DPAPI；控制台「API 访问密钥」创建）",
        "claude" => "无需凭据（留空）",
        "machine" => "无需凭据（留空）",
        "herald" => "API Key（可空 = 匿名；Herald auth.enabled 开启时必填，只写 DPAPI）",
        "kimi" => "API Key（sk-kimi-*，只写 DPAPI）",
        "moonshot" => "API Key（开放平台 Key，只写 DPAPI；Bearer 直传）",
        "deepseek" => "API Key（只写 DPAPI）",
        "mimo" => "API Key（只写 DPAPI；Bearer 直传）",
        "qwen" => "API Key（sk-sp- 专属 Key，只写 DPAPI；Bearer 直传）",
        "sensenova" => "控制台 JWT（会话令牌，非 API Key；只写 DPAPI；过期卡面提示重取）",
        "codex" => "无需凭据（留空）",
        "copilot" => "PAT（需 copilot scope，只写 DPAPI）",
        "opencode" => "API Key（oc_sk，只写 DPAPI；读 Budgets 需 All 权限）",
        "http" => "API Key（可选，只写 DPAPI；默认 Bearer 头，可在 config.json 改）",
        _ => "Token（只写 DPAPI，JSON 仅存引用）",
    };

    private void ResetConnectionEditor()
    {
        _editingConnectionId = null;
        _connSaveButton.Content = "保存连接";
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
            console.PlaceholderText = "浏览器 F12 → 应用 → Cookies → api-platform_ph 的值";
        }
        _connTokenBox.Password = "";
        _connTokenBox.PlaceholderText = "";
    }

    /// <summary>连接表单辅助框显隐：用量端点框仅 qwen（官方额度口未开放）；控制台 Cookie 框仅 mimo（plan-manage 套餐用量）。</summary>
    private void SyncUsageBoxVisibility()
    {
        var type = SelectedString(_connTypeBox);
        if (_connUsageBox is { } box)
        {
            box.Visibility = type == "qwen" ? Visibility.Visible : Visibility.Collapsed;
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
    }

    /// <summary>连接 Settings 落盘：usage_endpoint 随表单值增删，其余高级项（auth_header 等）原样保留。</summary>
    private static Dictionary<string, string> MergeConnectionSettings(ConnectionConfig? existing, string? usageEndpoint)
    {
        var settings = existing?.Settings is { } keep
            ? new Dictionary<string, string>(keep, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(usageEndpoint))
        {
            settings.Remove("usage_endpoint");
        }
        else
        {
            settings["usage_endpoint"] = usageEndpoint!;
        }
        return settings;
    }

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
            _connectionList.Children.Add(Hint(_scopeType is { } type ? ProviderEmptyHint(type) : "尚无连接。"));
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
            Text = $"{connection.Id}{(connection.CredentialRef is null ? " · 无凭据" : " · 凭据已存")}{(connection.Enabled ? "" : " · 已停用")}",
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
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabledToggle, $"{connection.Id} 启用"); // SET-UX-11 读屏名：On/OffContent 均为空时读屏播报靠它（ux11 取证同模块开关匿名）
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

        var test = new Button { Content = "测试" };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(test, $"test-{connection.Id}"); // UIA 取证：点测试截反馈
        test.Click += async (_, _) => await TestConnectionAsync(connection);
        var edit = new Button { Content = "编辑" };
        edit.Click += (_, _) =>
        {
            _editingConnectionId = connection.Id;
            _connSaveButton.Content = "更新连接";
            _connIdBox.Text = connection.Id;
            _connIdBox.IsEnabled = false;
            _connEndpointBox.Text = connection.Endpoint ?? "";
            if (_connTypeBox.SelectedItem as string != connection.Type)
            {
                var typeIndex = -1;
                for (var i = 0; i < _connTypeBox.Items.Count; i++)
                {
                    if (_connTypeBox.Items[i] is string typeName && typeName == connection.Type)
                    {
                        typeIndex = i;
                        break;
                    }
                }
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
                console.PlaceholderText = "已保存（留空保持不变）"; // cookie 在 DPAPI，读不回明文——只提示不变
            }
            _connTokenBox.Password = "";
            _connTokenBox.PlaceholderText = "已保存（留空保持不变）";
        };
        var delete = new Button { Content = "删除" };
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
            "ok" => "✓ 测试通过",
            "degraded" => $"△ 降级{detail}",
            "failed" => $"✗ 测试失败{detail}",
            _ => "已保存 · 待验证",
        };
        chip.Foreground = new SolidColorBrush(state switch
        {
            "ok" => SeverityPalette.Rgb(255, 63, 185, 80), // 绿（HTTP 品牌绿同源）
            "failed" => SeverityPalette.Rgb(255, 248, 81, 73), // 红（Feedback error 同源）
            _ => SeverityPalette.Rgb(255, 245, 158, 11), // 琥珀（待验证/降级）
        });
    }

    private async Task TestConnectionAsync(ConnectionConfig connection)
    {
        if (!_runtime.ConnectionProviders.TryGetValue(connection.Type, out var provider))
        {
            Feedback(_connFeedback, $"✗ 连接类型 {connection.Type} 无 Provider。", error: true);
            return;
        }
        try
        {
            var result = await provider.TestAsync(connection, new ConnectionContext { Secrets = _runtime.Secrets }, CancellationToken.None);
            var health = result.Health;
            // Detail 原样透出：通用文案（「降级（限流等）」）吞掉真实原因（凭据格式/4xx 响应体/响应结构），
            // 用户无法判断「明明连上了却报降级」是哪一环——真实原因必须可见（2026-10-09 用户实测反馈）
            var detail = string.IsNullOrEmpty(result.Detail) ? "" : $"：{result.Detail}";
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
                ConnectionHealthState.Healthy => $"✓ {connection.Id} 连接正常——在下方组件向导选该连接，或用「一键添加」即可上板。",
                ConnectionHealthState.Degraded => $"△ {connection.Id} 降级{detail}——仍可添加组件上板。",
                ConnectionHealthState.Offline => $"✗ {connection.Id} 不可达{detail}。",
                ConnectionHealthState.Unauthorized => $"✗ {connection.Id} 认证失败{detail}，检查 token。",
                _ => $"✗ {connection.Id} 状态未知{detail}。",
            }, error: health is not ConnectionHealthState.Healthy and not ConnectionHealthState.Degraded);
        }
        catch (Exception exception)
        {
            _connectionTestStates[connection.Id] = ("failed", $"：{exception.Message}");
            ApplyConnectionStateChip(connection);
            RefreshSourceRecommend();
            Feedback(_connFeedback, $"✗ 测试失败：{exception.Message}", error: true);
        }
    }
}
