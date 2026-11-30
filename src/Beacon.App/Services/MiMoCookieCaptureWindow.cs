using Beacon.Core.Abstractions;
using Beacon.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;

namespace Beacon.App.Services;

/// <summary>小米 MiMo 控制台 Cookie 录制窗（BEACON-OAUTH-001 §2）：独立 WebView2 用户数据目录
/// （%LOCALAPPDATA%\Beacon\webview-mimo，不污染用户日常浏览器 profile），只导航
/// platform.xiaomimimo.com；每次导航完成读 CookieManager，命中 api-platform_ph 即写 DPAPI
/// 并自动关窗。10 分钟超时自动关。窗口标题明示只读 xiaomimimo.com 的 Cookie。</summary>
internal sealed class MiMoCookieCaptureWindow
{
    private const string LoginUrl = "https://platform.xiaomimimo.com";
    private const string CookieName = "api-platform_ph";
    private const string CredentialRef = "mimo:console";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    private readonly ISecretStore _secrets;
    private readonly Action<string, bool> _feedback;
    private Window? _window;
    private WebView2? _web;
    private DispatcherTimer? _timeoutTimer;
    private bool _captured;

    public MiMoCookieCaptureWindow(ISecretStore secrets, Action<string, bool> feedback)
    {
        _secrets = secrets;
        _feedback = feedback;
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
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Beacon", "webview-mimo");
        Directory.CreateDirectory(userDataFolder);
        try
        {
            InitializeAsync(userDataFolder);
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

    private async void InitializeAsync(string userDataFolder)
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, new CoreWebView2EnvironmentOptions());
            await _web!.EnsureCoreWebView2Async(environment);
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
            await _secrets.SetAsync(CredentialRef, value);
            _feedback(UiStrings.ConnMimoLoginSucceeded, false);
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
