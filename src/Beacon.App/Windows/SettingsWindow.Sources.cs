using Beacon.App.Services;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Beacon.App.Windows;

internal sealed partial class SettingsWindow
{
    // —— V2-SOURCES-1：数据来源页（2026-12-02 用户令 v2 原型落地，原型 docs/design/settings-redesign
    //    prototype-v2.html §sources）——17 个 Provider 不再各占左栏一行，收编为本页服务卡网格；
    //    选中服务后下方内嵌 BuildProviderPage 全套接线（连接编辑器/三步向导/组件/动作/树编辑器零改动）。

    /// <summary>Provider 类型清单（原 _modules 的 ConnectionType 集合）：服务卡与 OpenModule 类型跳转共用。</summary>
    internal static readonly string[] ProviderTypes =
    [
        "github", "jenkins", "machine", "herald", "bigmodel", "ark", "claude", "kimi",
        "moonshot", "deepseek", "mimo", "codex", "copilot", "opencode", "qwen", "sensenova", "http",
    ];

    /// <summary>Provider 类型 → Segoe Fluent 兜底字形（原 _modules 行图标；品牌图优先由 MakeModuleIcon 负责）。</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> ProviderGlyphs = new()
    {
        ["github"] = "\ue943",
        ["jenkins"] = "\ue9d5",
        ["machine"] = "\ue772",
        ["herald"] = "\ue7be",
        ["bigmodel"] = "\ue945",
        ["ark"] = "\uE7C3",
        ["claude"] = "\ue8bd",
        ["kimi"] = "\ue823",
        ["moonshot"] = "\ue8c7",
        ["deepseek"] = "\ue7bf",
        ["mimo"] = "\uE7F8",
        ["codex"] = "\uE99A",
        ["copilot"] = "\uE99B",
        ["opencode"] = "\uEA8F",
        ["qwen"] = "\uE753",
        ["sensenova"] = "\uE706",
        ["http"] = "\ue774",
    };

    /// <summary>数据来源页当前选中服务（ConnectionType；空=详情区占位提示）。</summary>
    private string _selectedServiceType = "";
    private readonly System.Collections.Generic.Dictionary<string, Button> _serviceCardButtons = [];
    private TextBlock? _sourcesHint; // 页级反馈（添加服务引导等）

    /// <summary>Provider 类型的临时模块定义（DisplayName/Subtitle 走既有 nav.module.{type}.* 词条）。</summary>
    private static ModuleDef ProviderModule(string type) => new(type, ProviderGlyphs.GetValueOrDefault(type, "\ue774"), type);

    /// <summary>数据来源页：服务卡网格（图标/状态 chip/名称/状态句）+ 选中服务详情（启用开关 + Provider 全套页）。</summary>
    private UIElement BuildSourcesPage()
    {
        var page = PageShell();

        // 页头：标题 + 副标题，右侧「添加服务」
        var head = new Grid { ColumnSpacing = 12 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var headText = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        headText.Children.Add(new TextBlock { Text = UiStrings.PageSourcesTitle, FontSize = DesignTokens.FontDisplay, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        headText.Children.Add(Hint(UiStrings.PageSourcesSubtitle));
        Grid.SetColumn(headText, 0);
        head.Children.Add(headText);
        var addService = new Button { Content = UiStrings.PageSourcesAddService, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(addService, "sources-add-service");
        addService.Click += (_, _) => SelectFirstUnconnectedService();
        Grid.SetColumn(addService, 1);
        head.Children.Add(addService);
        page.Children.Add(head);

        // 服务区标题
        page.Children.Add(SectionTitle(UiStrings.PageSourcesServices));
        page.Children.Add(Hint(UiStrings.PageSourcesServicesNote));

        // 服务卡网格：3 列 Grid，17 类型 → 6 行（右侧 _rightHost 已滚动）
        _serviceCardButtons.Clear();
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (var column = 0; column < 3; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        var types = ProviderTypes;
        for (var index = 0; index < types.Length; index++)
        {
            var row = index / 3;
            if (index % 3 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            var card = BuildServiceCard(types[index]);
            Grid.SetRow(card, row);
            Grid.SetColumn(card, index % 3);
            grid.Children.Add(card);
        }
        page.Children.Add(grid);

        page.Children.Add(_sourcesHint = new TextBlock
        {
            Text = "",
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)),
            TextWrapping = TextWrapping.Wrap,
        });

        // 详情：选中服务的启用开关行 + Provider 全套页；未选中给占位提示
        if (_selectedServiceType.Length == 0 || !ProviderTypes.Contains(_selectedServiceType))
        {
            page.Children.Add(Hint(UiStrings.PageSourcesDetailEmpty));
            return page;
        }
        page.Children.Add(BuildServiceDetail(_selectedServiceType));
        return page;
    }

    /// <summary>服务卡（Button）：图标 + 状态 chip（已启用绿/已停用琥珀/未连接灰）+ 名称 + 状态句。</summary>
    private Button BuildServiceCard(string type)
    {
        var module = ProviderModule(type);
        var connections = _runtime.Config.Connections.Where(c => c.Type == type).ToList();
        var widgetCount = ModuleDescriptors(type).Count(d => _runtime.Config.Widgets.Any(w => w.Type == d.Type));
        var enabled = connections.Count > 0 && connections.All(c => c.Enabled);
        var (chipText, chipColor) = connections.Count == 0
            ? (UiStrings.PageSourcesServiceNone, SeverityPalette.Rgb(255, 139, 148, 158))
            : enabled
                ? (UiStrings.PageSourcesServiceOn, SeverityPalette.Rgb(255, 63, 185, 80))
                : (UiStrings.PageSourcesServiceOff, SeverityPalette.Rgb(255, 210, 153, 34));

        var content = new StackPanel { Spacing = 6, Padding = new Thickness(4, 2, 4, 4) };
        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = MakeModuleIcon(module);
        icon.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(icon, 0);
        top.Children.Add(icon);
        var chip = new Border
        {
            Background = new SolidColorBrush(chipColor),
            CornerRadius = DesignTokens.RadiusControl,
            Padding = new Thickness(6, 1, 6, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = chipText,
                FontSize = DesignTokens.FontFootnote,
                Foreground = new SolidColorBrush(ThemeColors.IconOnTint(chipColor)), // 按 chip 底色亮度选黑/白（≥4.5:1）
            },
        };
        Grid.SetColumn(chip, 2);
        top.Children.Add(chip);
        content.Children.Add(top);
        content.Children.Add(new TextBlock
        {
            Text = module.DisplayName,
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        });
        content.Children.Add(new TextBlock
        {
            Text = ProviderStatus(module, connections, widgetCount),
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        });

        var card = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = DesignTokens.RadiusCard,
            BorderThickness = new Thickness(1),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(card, $"sources-service-{type}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, module.DisplayName);
        // 选中态：灰底 + 品牌粉描边（对齐左栏行选中语言，用户令 v2 卡片描边）
        var selected = type == _selectedServiceType;
        card.Background = SelectedCardBackground(selected);
        card.BorderBrush = new SolidColorBrush(selected
            ? ThemeColors.Brand()
            : ThemeColors.TextTertiary()); // 未选中：主题感知弱描边（深浅主题都可读）
        card.Click += (_, _) =>
        {
            _selectedServiceType = type;
            _rightHost.Content = BuildSourcesPage(); // 整页重建：选中态与详情同步刷新（同 SelectModule 口径）
        };
        _serviceCardButtons[type] = card;
        return card;
    }

    /// <summary>选中服务详情：启用开关行（写 ConnectionType 启停，注册 _moduleToggles 兼容 SyncModuleToggles）
    /// + BuildProviderPage 全套（scope 先行设定——连接编辑器/向导/动作步骤按类型装配）。</summary>
    private UIElement BuildServiceDetail(string type)
    {
        var module = ProviderModule(type);
        var detail = new StackPanel { Spacing = 14, Padding = new Thickness(4, 2, 4, 16) };

        var statusRow = new Grid { ColumnSpacing = 12 };
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var statusStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        var connections = _runtime.Config.Connections.Where(c => c.Type == type).ToList();
        var widgetCount = ModuleDescriptors(type).Count(d => _runtime.Config.Widgets.Any(w => w.Type == d.Type));
        var detailIcon = MakeModuleIcon(module);
        detailIcon.VerticalAlignment = VerticalAlignment.Center;
        statusStack.Children.Add(detailIcon);
        statusStack.Children.Add(new TextBlock
        {
            Text = module.DisplayName,
            FontSize = DesignTokens.FontDisplay,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        });
        statusStack.Children.Add(new TextBlock
        {
            Text = connections.Count == 0
                ? UiStrings.PageSourcesServiceNone
                : connections.All(c => c.Enabled) ? UiStrings.PageSourcesServiceOn : UiStrings.PageSourcesServiceOff,
            FontSize = DesignTokens.FontCaptionEmphasis,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            VerticalAlignment = VerticalAlignment.Center,
        });
        statusStack.Children.Add(new TextBlock
        {
            Text = widgetCount > 0 ? UiStrings.PageSourcesServiceWidgets(widgetCount) : UiStrings.PageSourcesServiceNoWidget,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(statusStack, 0);
        statusRow.Children.Add(statusStack);
        // 启用开关：语义沿原左栏行（SetConnectionTypeEnabled 落库 + PinsChanged 重建宿主）
        var toggle = new ToggleSwitch
        {
            OnContent = "",
            OffContent = "",
            IsOn = TypeEnabled(type),
            MinWidth = 44,
            Width = 44,
            VerticalAlignment = VerticalAlignment.Center,
        };
        toggle.Toggled += (_, _) =>
        {
            if (_syncingToggles)
            {
                return;
            }
            _runtime.SetConnectionTypeEnabled(type, toggle.IsOn);
            PinsChanged?.Invoke(); // 停用/启用必须重建 L0（漏发导致停用后悬浮框不消失，2026-10-09 修）
        };
        _moduleToggles[type] = toggle; // SyncModuleToggles 按类型回写（RebuildConnections 测试后对齐）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, $"module-toggle-{type}"); // UIA 锚沿用（原左栏行开关）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, UiStrings.NavToggleName(module.DisplayName));
        Grid.SetColumn(toggle, 1);
        statusRow.Children.Add(toggle);
        detail.Children.Add(statusRow);

        // Provider 全套页：scope 与 SelectModule(provider) 同口径后再装配
        _scopeType = module.ConnectionType;
        _scopeDescriptors = ModuleDescriptors(module.ConnectionType!);
        detail.Children.Add(BuildProviderPage(module, fromSources: true));
        return detail;
    }

    /// <summary>「添加服务」：选第一个未连接类型的服务卡开始新增；全部已连接给提示。</summary>
    private void SelectFirstUnconnectedService()
    {
        var target = ProviderTypes.FirstOrDefault(type => !_runtime.Config.Connections.Any(c => c.Type == type));
        if (target is null)
        {
            if (_sourcesHint is { } hint)
            {
                Feedback(hint, UiStrings.PageSourcesAddServicePick, error: false);
            }
            return;
        }
        _selectedServiceType = target;
        _rightHost.Content = BuildSourcesPage();
    }

    /// <summary>类型跳转兼容（V2-NAV-1）：OpenModule(type) → 打开数据来源页并选中服务卡。</summary>
    private void OpenSourcesService(string type)
    {
        _selectedServiceType = type;
        var sources = _modules.FirstOrDefault(m => m.Key == "sources");
        if (sources is not null)
        {
            SelectModule(sources);
        }
    }
}
