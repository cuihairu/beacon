using Beacon.Connections;
using Beacon.Core.Abstractions;
using Beacon.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;

namespace Beacon.App.Services;

/// <summary>小米 MiMo 控制台 Cookie 录制窗（BEACON-OAUTH-001 §2）：WinUI WebView2 默认用户数据目录
/// （应用专属 &lt;exe&gt;.WebView2，不碰用户浏览器 profile），只导航 platform.xiaomimimo.com；每次导航
/// 完成读 CookieManager，命中 api-platform_ph 即写 DPAPI 并自动关窗。10 分钟超时自动关。
/// Cookie 写到当前连接的 console_credential_ref（缺省 mimo:console），与 Provider 读取口径一致；
/// 窗口标题明示只读 xiaomimimo.com 的 Cookie。</summary>
internal sealed class MiMoCookieCaptureWindow
{
    private const string LoginUrl = "https://platform.xiaomimimo.com";
    private const string CookieName = "api-platform_ph";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    private readonly ISecretStore _secrets;
    private readonly string _credentialRef;
    private readonly Action<string, bool> _feedback;
    private readonly Action? _onCaptured;
    private Window? _window;
    private WebView2? _web;
    private DispatcherTimer? _timeoutTimer;
    private bool _captured;

    public MiMoCookieCaptureWindow(
        ISecretStore secrets,
        Action<string, bool> feedback,
        Action? onCaptured = null,
        string? credentialRef = null)
    {
        _secrets = secrets;
        _feedback = feedback;
        _onCaptured = onCaptured;
        _credentialRef = string.IsNullOrWhiteSpace(credentialRef)
            ? MiMoUsageProvider.DefaultConsoleCredentialRef
            : credentialRef.Trim();
    }

    /// <summary>打开录制窗。已有 WebView2 Runtime 即可；初始化失败走 feedback 不抛。</summary>
    public void Show()
    {
        _window = new Window { Title = UiStrings.ConnMimoLoginTitle };
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var notice = new TextBlock
        {
            Text = UiStrings.ConnMimoLoginNotice,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(12, 8, 12, 8),
            FontSize = 12,
        };
        Grid.SetRow(notice, 0);
        root.Children.Add(notice);
        _web = new WebView2();
        Grid.SetRow(_web, 1);
        root.Children.Add(_web);
        _window.Content = root;
        _window.Closed += (_, _) => Cleanup();
        try
        {
            InitializeAsync();
        }
        catch (Exception exception)
        {
            _feedback($"✗ {UiStrings.ConnMimoLoginFailed(exception.Message)}", true);
            _window.Close();
            return;
        }
        _timeoutTimer = new DispatcherTimer { Interval = Timeout };
        _timeoutTimer.Tick += (_, _) =>
        {
            _timeoutTimer?.Stop();
            if (!_captured)
            {
                _feedback(UiStrings.ConnMimoLoginTimeout, false);
                _window?.Close();
            }
        };
        _timeoutTimer.Start();
        _window.Activate();
    }

    private async void InitializeAsync()
    {
        try
        {
            // 用户数据目录走 WinUI 默认（应用专属 <exe>.WebView2 目录，本就不碰用户浏览器 profile）；
            // CoreWebView2Environment.CreateAsync 在 WindowsAppSDK 1.6 投影里与独立 WebView2 包同名
            // 类型冲突（CI 46436130877/46436831204 实证 2/3 参均「无重载」），无参路径零歧义。
            await _web!.EnsureCoreWebView2Async();
            var core = _web.CoreWebView2;
            core.NavigationCompleted += async (_, args) =>
            {
                if (args.IsSuccess)
                {
                    await ReadCookieAsync(core);
                }
            };
            core.Navigate(LoginUrl);
        }
        catch (Exception exception)
        {
            _feedback($"✗ {UiStrings.ConnMimoLoginFailed(exception.Message)}", true);
            _window?.Close();
        }
    }

    private async Task ReadCookieAsync(CoreWebView2 core)
    {
        var cookies = await core.CookieManager.GetCookiesAsync(LoginUrl);
        var match = cookies.FirstOrDefault(c => c.Name == CookieName && c.Value.Length > 0);
        if (match is not null)
        {
            await CaptureAsync(match.Value);
        }
    }

    private async Task CaptureAsync(string value)
    {
        if (_captured)
        {
            return;
        }
        _captured = true;
        try
        {
            await _secrets.SetAsync(_credentialRef, value);
            _feedback(UiStrings.ConnMimoLoginSucceeded, false);
            _onCaptured?.Invoke(); // 登录完成后立即打断退避并刷新连接状态，不等下个轮询节拍
        }
        catch (Exception exception)
        {
            _feedback($"✗ {UiStrings.ConnMimoLoginFailed(exception.Message)}", true);
        }
        finally
        {
            _window?.Close();
        }
    }

    private void Cleanup()
    {
        _timeoutTimer?.Stop();
        _timeoutTimer = null;
        _web = null;
        _window = null;
    }
}
