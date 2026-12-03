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

        var addService = new Button { Content = UiStrings.PageSourcesAddService };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(addService, "sources-add-service");
        addService.Click += (_, _) => SelectFirstUnconnectedService();
        page.Children.Add(V2PageHead(UiStrings.PageSourcesTitle, UiStrings.PageSourcesSubtitle, addService));

        page.Children.Add(V2SectionHead(UiStrings.PageSourcesServices, UiStrings.PageSourcesServicesNote));

        // 原型 4 张代表服务卡 + 「全部服务」折叠区；17 个真实 Provider 一个不少，只是不挤在首屏。
        _serviceCardButtons.Clear();
        string[] featured = ["kimi", "github", "deepseek", "machine"];
        var featuredGrid = BuildServiceCardGrid(featured, 4);
        page.Children.Add(featuredGrid);

        var rest = ProviderTypes.Where(type => !featured.Contains(type)).ToArray();
        var allServices = new Expander
        {
            Header = UiStrings.PageServicesAll,
            Content = BuildServiceCardGrid(rest, 4),
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        // 折叠区里的服务卡不在 UIA 树；给折叠头稳定锚，取证/自动化先展开再找卡，
        // 不需要为了可见性牺牲 v2 原型「全部服务」默认收起的形态。
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(allServices, "sources-all-services");
        page.Children.Add(allServices);

        page.Children.Add(_sourcesHint = new TextBlock
        {
            Text = "",
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)),
            TextWrapping = TextWrapping.Wrap,
        });

        if (_selectedServiceType.Length == 0 || !ProviderTypes.Contains(_selectedServiceType))
        {
            page.Children.Add(Hint(UiStrings.PageSourcesDetailEmpty));
            return page;
        }
        page.Children.Add(BuildServiceDetail(_selectedServiceType));
        return page;
    }

    /// <summary>服务卡网格（原型 .service-grid）：列数由调用方给定， featured 4 列 / 全部服务 3 列。</summary>
    private Grid BuildServiceCardGrid(IReadOnlyList<string> types, int columns)
    {
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (var i = 0; i < columns; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        for (var index = 0; index < types.Count; index++)
        {
            var row = index / columns;
            if (row >= grid.RowDefinitions.Count)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            var card = BuildServiceCard(types[index]);
            Grid.SetRow(card, row);
            Grid.SetColumn(card, index % columns);
            grid.Children.Add(card);
        }
        return grid;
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
        var connections = _runtime.Config.Connections.Where(c => c.Type == type).ToList();
        var widgetCount = ModuleDescriptors(type).Count(d => _runtime.Config.Widgets.Any(w => w.Type == d.Type));
        var connected = connections.Count > 0;
        var enabled = connections.Any(c => c.Enabled);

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
            PinsChanged?.Invoke();
        };
        _moduleToggles[type] = toggle;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, $"module-toggle-{type}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, UiStrings.NavToggleName(module.DisplayName));

        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        chips.Children.Add(V2Chip(
            !connected ? UiStrings.PageSourcesServiceNone : enabled ? UiStrings.PageSourcesServiceOn : UiStrings.PageSourcesServiceOff,
            !connected ? V2ChipTone.Warn : enabled ? V2ChipTone.Good : V2ChipTone.Neutral));
        chips.Children.Add(V2Chip(widgetCount > 0 ? UiStrings.PageSourcesServiceWidgets(widgetCount) : UiStrings.PageSourcesServiceNoWidget));
        detail.Children.Add(V2PageHead(module.DisplayName, module.Subtitle, toggle));

        var retest = new Button { Content = UiStrings.PageSourcesRetest };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(retest, $"sources-retest-{type}");
        retest.Click += async (_, _) => await RetestServiceAsync(type);
        var statusLine = new StackPanel { Spacing = 4 };
        statusLine.Children.Add(V2Between(chips, retest));
        var next = new TextBlock
        {
            Text = enabled ? UiStrings.PageSourcesNextAdd : UiStrings.PageSourcesNextTest,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        };
        statusLine.Children.Add(next);
        detail.Children.Add(V2Panel(UiStrings.PageSourcesStatusTitle, UiStrings.PageSourcesTestNote, statusLine));

        _scopeType = module.ConnectionType;
        _scopeDescriptors = ModuleDescriptors(module.ConnectionType!);
        detail.Children.Add(V2Panel(UiStrings.PageSourcesConnectionsTitle, UiStrings.PageSourcesConnectionsNote, BuildProviderPage(module, fromSources: true)));

        var refresh = new StackPanel { Spacing = 6 };
        refresh.Children.Add(new TextBlock
        {
            Text = UiStrings.PageSourcesRefreshInherited,
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
        });
        var refreshLink = new HyperlinkButton
        {
            Content = UiStrings.PageGeneralPollHeader,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(refreshLink, "sources-open-refresh");
        refreshLink.Click += (_, _) =>
        {
            var general = _modules.FirstOrDefault(m => m.Key == "general");
            if (general is not null)
            {
                SelectModule(general);
            }
        };
        refresh.Children.Add(refreshLink);
        detail.Children.Add(V2Panel(UiStrings.PageSourcesRefreshTitle, null, refresh));
        return detail;
    }

    /// <summary>详情面板「重新测试」：复用连接编辑器的真实测试链，不造绿灯。</summary>
    private async Task RetestServiceAsync(string type)
    {
        var connection = _runtime.Config.Connections.FirstOrDefault(c => c.Type == type);
        if (connection is null)
        {
            if (_sourcesHint is { } hint)
            {
                Feedback(hint, UiStrings.PageSourcesNotTestedFeedback, error: true);
            }
            return;
        }
        await TestConnectionAsync(connection);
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
