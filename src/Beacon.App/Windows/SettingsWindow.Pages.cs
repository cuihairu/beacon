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
using Microsoft.Extensions.DependencyInjection;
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
    // —— 页面：常规 ——

    private UIElement BuildGeneralPage()
    {
        var page = PageShell();
        // V2 逐页对齐：页头 + 两张分区卡（启动与入口 / 刷新）。控件与 UIA 锚全部沿用，旧的详细提示
        // 收进 ToolTip，不再在页面正文堆成一长列；关于/更新作为折叠区放在页尾，功能不丢。
        page.Children.Add(V2PageHead(UiStrings.PageGeneralTitle, UiStrings.PageGeneralSubtitle));

        _hotkeyBox = new TextBox { Text = _runtime.Config.App.Hotkey, MaxWidth = 240 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_hotkeyBox, "hotkey-box");
        _hotkeyBox.LostFocus += (_, _) => SaveHotkey();
        ToolTipService.SetToolTip(_hotkeyBox, UiStrings.PageGeneralHotkeyHint);
        _hotkeyFeedback = new TextBlock
        {
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)),
            TextWrapping = TextWrapping.Wrap,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_hotkeyFeedback, "hotkey-feedback");

        _startupToggle = new ToggleSwitch { IsOn = _runtime.Config.App.LaunchOnStartup };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_startupToggle, "startup-toggle");
        _startupToggle.Toggled += (_, _) => SaveStartup();
        ToolTipService.SetToolTip(_startupToggle, UiStrings.PageGeneralStartupHint);

        _languageBox = new ComboBox { MaxWidth = 220 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_languageBox, "language-box");
        foreach (var item in new[] { ("", UiStrings.SettingsLanguageAuto), ("zh", "简体中文"), ("en", "English") })
        {
            var languageTag = item.Item1.Length == 0 ? "auto" : item.Item1;
            var languageItem = new ComboBoxItem { Content = item.Item2, Tag = item.Item1 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(languageItem, $"language-{languageTag}");
            _languageBox.Items.Add(languageItem);
        }
        _languageBox.SelectedIndex = IndexOfTag(_languageBox, _runtime.Config.App.Language);
        _languageBox.SelectionChanged += (_, _) => SaveLanguage();
        ToolTipService.SetToolTip(_languageBox, UiStrings.PageGeneralLanguageHint);

        _pollBox = new ComboBox { MaxWidth = 240 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_pollBox, "poll-interval-box");
        foreach (var preset in PollIntervalOptions.Presets)
        {
            var pollItem = new ComboBoxItem { Content = preset.Label, Tag = preset.Seconds.ToString(CultureInfo.InvariantCulture) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(pollItem, $"poll-{preset.Seconds}");
            _pollBox.Items.Add(pollItem);
        }
        var configuredPoll = _runtime.Config.App.PollIntervalSeconds;
        if (configuredPoll > 0 && !PollIntervalOptions.IsPreset(configuredPoll))
        {
            var customItem = new ComboBoxItem { Content = PollIntervalOptions.CustomLabel(configuredPoll), Tag = configuredPoll.ToString(CultureInfo.InvariantCulture) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(customItem, "poll-custom");
            _pollBox.Items.Add(customItem);
        }
        _pollBox.SelectedIndex = IndexOfTag(_pollBox, configuredPoll > 0 ? configuredPoll.ToString(CultureInfo.InvariantCulture) : "0");
        _pollBox.SelectionChanged += (_, _) => SavePoll();
        ToolTipService.SetToolTip(_pollBox, UiStrings.PageGeneralPollHint);

        _lowPowerToggle = new ToggleSwitch { IsOn = _runtime.Config.App.LowPowerReducePolling };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_lowPowerToggle, "low-power-poll-toggle");
        _lowPowerToggle.Toggled += (_, _) => SaveLowPowerPolling();

        // P0-2：生效时机 hint 挂语言无关语义锚，CI 只读语义键、不再依赖「注册表 Run 键/下次登录」文案。
        var startupHint = FieldHint(UiStrings.PageGeneralStartupHint);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(startupHint, "hint.general.startup");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(startupHint, "hint.general.startup");
        page.Children.Add(V2SectionHead(UiStrings.PageGeneralSectionStart, UiStrings.PageGeneralSectionStartNote));
        page.Children.Add(V2Card(
            V2Row(UiStrings.PageGeneralStartupHeader, UiStrings.PageGeneralStartupDesc, _startupToggle,
                startupHint),
            V2Row(UiStrings.PageGeneralHotkeyHeader, UiStrings.PageGeneralHotkeyDesc, _hotkeyBox, _hotkeyFeedback),
            V2Row(UiStrings.SettingsLanguage, UiStrings.PageGeneralLanguageDesc, _languageBox)));

        page.Children.Add(V2SectionHead(UiStrings.PageGeneralSectionRefresh, UiStrings.PageGeneralSectionRefreshNote));
        page.Children.Add(V2Card(
            V2Row(UiStrings.PageGeneralPollHeader, UiStrings.PageGeneralPollDesc, _pollBox,
                FieldHint(UiStrings.PageGeneralPollHint)),
            V2Row(UiStrings.PageGeneralLowPower, UiStrings.PageGeneralLowPowerDesc, _lowPowerToggle)));

        page.Children.Add(new Expander
        {
            Header = UiStrings.PageAboutExpander,
            Content = BuildAboutSection(),
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });
        return page;
    }

    /// <summary>组件中心（Component Center）：当前全部可展示组件（widgets.json 实例）按真实注册类型
    /// 分组（ComponentCenterCatalog 类别，纯 Core 单源）列出，勾选=显示、取消=隐藏；隐藏集落
    /// config.json hiddenComponents（AppConfig.HiddenComponents），主宿主面板与独立悬浮框只渲染
    /// 未隐藏组件（两宿主 ReloadTiles 同口径过滤），重启保留。钉选/布局数据不动，重新勾选即恢复。
    /// 页首「展示载体」区（ISLAND-RING-1 扩围②，2026-11-07 用户令）：悬浮岛/悬浮框/看板三项勾选
    /// ——「一个页面决定显示什么 + 用什么显示」；旧开关收编到这一处，本页其它位置零重复入口。</summary>
    private UIElement BuildComponentCenterPage()
    {
        var page = PageShell();
        var styleButton = new Button { Content = UiStrings.PageComponentsOpenStyle };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(styleButton, "components-open-style");
        styleButton.Click += (_, _) =>
        {
            var style = _modules.FirstOrDefault(m => m.Key == "style");
            if (style is not null)
            {
                SelectModule(style);
            }
        };
        page.Children.Add(V2PageHead(UiStrings.PageCenterTitle, UiStrings.PageCenterHint, styleButton));

        page.Children.Add(V2SectionHead(UiStrings.PageComponentsCatalog, UiStrings.PageComponentsCatalogNote));
        page.Children.Add(BuildComponentCatalogTable());

        page.Children.Add(V2SectionHead(UiStrings.PageComponentsCapabilityTitle, UiStrings.PageComponentsCapabilityNote));
        page.Children.Add(V2Card(
            BuildCapabilityRow(UiStrings.PageComponentsCapPercent, UiStrings.PageComponentsCapPercentDesc,
                [UiStrings.PageComponentsStyleBar, UiStrings.PageStyleRing, UiStrings.PageStyleNumber, UiStrings.PageComponentsStylePool, UiStrings.PageComponentsStyleAquarium]),
            BuildCapabilityRow(UiStrings.PageComponentsCapMultiWindow, UiStrings.PageComponentsCapMultiWindowDesc,
                [UiStrings.PageComponentsCapMultiWindow]),
            BuildCapabilityRow(UiStrings.PageComponentsCapMultiMetric, UiStrings.PageComponentsCapMultiMetricDesc,
                [UiStrings.PageComponentsStyleLine]),
            BuildCapabilityRow(UiStrings.PageComponentsCapAmount, UiStrings.PageComponentsCapAmountDesc,
                [UiStrings.PageComponentsStyleLine]),
            BuildCapabilityRow(UiStrings.PageComponentsCapStatus, UiStrings.PageComponentsCapStatusDesc,
                [UiStrings.PageComponentsStyleLine, UiStrings.PageComponentsTimeline])));

        var groups = ComponentCenterCatalog.Group(_runtime.Config.Widgets);
        var legacy = new StackPanel { Spacing = 8 };
        if (groups.Count == 0)
        {
            legacy.Children.Add(Hint(UiStrings.PageCenterEmptyHint));
        }
        else
        {
            legacy.Children.Add(BuildComponentCenterHeader());
            foreach (var group in groups)
            {
                legacy.Children.Add(SectionTitle(UiStrings.PageCenterGroupCount(group.DisplayName, group.Items.Count)));
                if (group.Key == ComponentCenterCatalog.CategoryIsland)
                {
                    legacy.Children.Add(BuildIslandSection(group));
                }
                else
                {
                    foreach (var item in group.Items)
                    {
                        legacy.Children.Add(BuildComponentCenterRow(item));
                    }
                }
            }
        }
        // 默认展开（SET-UX-04 去向投影是本页主内容，不是进阶项）：折叠态 Expander 不渲染内容，
        // 四列行整段离 UIA 树——组件中心页的「桌面/悬浮岛去向 + 阻挡原因」与全局显隐勾选
        // （component-center-*）全部不可见不可达。v2 汇总表现已单独承载，这里仍是判定单源出口。
        page.Children.Add(new Expander
        {
            Header = UiStrings.PageComponentsAdvanced,
            Content = legacy,
            IsExpanded = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });
        return page;
    }

    /// <summary>原型 §components 组件清单表：组件 / 来源 / 数据能力 / 显示位置 / 动作 / 样式，全部取真实配置。</summary>
    private UIElement BuildComponentCatalogTable()
    {
        var rows = new List<FrameworkElement[]>();
        foreach (var widget in _runtime.Config.Widgets)
        {
            var descriptor = AllWidgetDescriptors().FirstOrDefault(d => d.Type == widget.Type);
            var connection = _runtime.Config.Connections.FirstOrDefault(c => c.Id == widget.ConnectionId);
            var capability = WidgetActionCatalog.Of(widget.Type);
            var actionLabels = capability.BuiltIn.Select(UiStrings.ProviderStepBuiltIn)
                .Concat(capability.Configurable.Select(UiStrings.ActionTypeLabel));
            var kinds = descriptor?.DataKinds.Count > 0
                ? string.Join(" · ", descriptor.DataKinds.Select(DisplayTemplateKinds.Describe))
                : UiStrings.PageComponentsCapStatus;
            var state = _runtime.Host.GetState(widget.Id);
            // 显示位置按类型能力/宿主渲染面派生：桌面看 PinSupported（L0 准入），岛看悬浮能力标记，
            // 看板/详情是宿主通用载体（QuickPanelWindow 收全部组件状态、详情窗对全部组件开放）。
            var placements = new List<string>();
            if (descriptor?.PinSupported == true)
            {
                placements.Add(UiStrings.PageComponentPlacementDesktop);
            }
            if (descriptor is { FloatingSupported: true } or { FloatingOptIn: true })
            {
                placements.Add(UiStrings.PageComponentPlacementIsland);
            }
            placements.Add(UiStrings.PageComponentPlacementBoard);
            placements.Add(UiStrings.PageComponentPlacementDetail);
            var cell = new StackPanel { Spacing = 2 };
            cell.Children.Add(new TextBlock { Text = ComponentCenterCatalog.ItemLabel(widget), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            cell.Children.Add(new TextBlock
            {
                Text = state?.Summary ?? UiStrings.PageCenterNoSource,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            });
            rows.Add([
                cell,
                new TextBlock { Text = connection is null ? UiStrings.PageCenterNoSource : UiStrings.NavModuleName(connection.Type), TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = kinds, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = string.Join(" · ", placements), TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = string.Join(" · ", actionLabels), TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = ComponentCatalogStyle(widget, descriptor, state), TextWrapping = TextWrapping.Wrap },
            ]);
        }
        if (rows.Count == 0)
        {
            rows.Add([new TextBlock { Text = UiStrings.PageCenterEmptyHint }, new TextBlock(), new TextBlock(), new TextBlock(), new TextBlock(), new TextBlock()]);
        }
        return V2Table(
        [
            new GridLength(1.2, GridUnitType.Star), new GridLength(0.8, GridUnitType.Star), new GridLength(1, GridUnitType.Star),
            new GridLength(0.8, GridUnitType.Star), new GridLength(1.2, GridUnitType.Star), new GridLength(0.7, GridUnitType.Star),
        ],
        [
            UiStrings.PageComponentsColWidget, UiStrings.PageComponentsColSource, UiStrings.PageComponentsColCapability,
            UiStrings.PageComponentsColPlacement, UiStrings.PageComponentsColAction, UiStrings.PageComponentsColStyle,
        ],
        rows,
        narrow: IsNarrowPane());
    }

    /// <summary>清单表「样式」列：优先真实落盘的声明式模板身份（Identify），其次组件级传统档覆盖
    /// （ProgressStyles 单源），再按类型数据能力取推荐模板；能力未声明时给中性文案，不造统一占位。</summary>
    private string ComponentCatalogStyle(WidgetConfig widget, WidgetTypeDescriptor? descriptor, WidgetState? state)
    {
        if (widget.Components is { } components
            && components.TryGetValue("tile", out var tile)
            && DisplayTemplates.Identify(tile) is { } templateId)
        {
            return UiStrings.DisplayTemplateName(templateId);
        }
        if (widget.Config.Keys.Any(key =>
                key.Equals("progressStyle", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith(ProgressStyles.SurfaceKeyPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            var style = ProgressStyles.ResolveFor(widget.Config, ProgressStyles.SurfaceDesktop,
                _runtime.Config.App.Appearance.ProgressStyle);
            return style switch
            {
                ProgressStyles.Pool => UiStrings.PageComponentsStylePool,
                ProgressStyles.Aquarium => UiStrings.PageComponentsStyleAquarium,
                ProgressStyles.Ring => UiStrings.PageStyleRing,
                ProgressStyles.Number => UiStrings.PageStyleNumber,
                _ => UiStrings.PageComponentsStyleBar,
            };
        }
        var kinds = descriptor is { DataKinds.Count: > 0 } ? descriptor.DataKinds : null;
        return WidgetStyleAdvice.List(kinds, state).FirstOrDefault(advice => advice.Recommended)?.Name
            ?? UiStrings.PageComponentsStyleByCapability;
    }

    /// <summary>数据能力对照单行（V2-COMPONENTS-1）：左侧能力名+依据描述，右侧样式 chip 组；
    /// 只读展示（原型语义「这是 UI 筛选样式的唯一依据」）。</summary>
    private FrameworkElement BuildCapabilityRow(string title, string desc, string[] chips)
    {
        var card = new Border
        {
            Padding = new Thickness(12, 8, 12, 8),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
        };
        var grid = new Grid { ColumnSpacing = 12 };
        // P2-5（NARROW-PANE-1204）：左列给最小宽 + chip 列 Star——chip 组原 Auto 按未换行内容取宽，
        // 窄窗把左列描述挤成逐字符换行；chip 列 Star 后与左列共享收缩，chip 行竖排、描述不塌。
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 220 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        var left = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        left.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);
        // P2-5（NARROW-PANE-1204）：chip 列已改星号列，横排 StackPanel 溢出即静默裁切；WrapRowPanel 装得下
        // 时仍是单行（宽窗观感不变），窄窗自动折行，读屏/文本断言口径不变。
        var chipRow = new WrapRowPanel { Gap = 6, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var chip in chips)
        {
            chipRow.Children.Add(new Border
            {
                Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
                BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
                BorderThickness = new Thickness(1),
                CornerRadius = DesignTokens.RadiusControl,
                Padding = new Thickness(7, 1, 7, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = chip,
                    FontSize = DesignTokens.FontFootnote + 1,
                    Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                },
            });
        }
        Grid.SetColumn(chipRow, 1);
        grid.Children.Add(chipRow);
        card.Child = grid;
        return card;
    }

    /// <summary>组件中心四列表头（SET-UX-04，2026-11-24 原型落地批2）：与行内 Grid 同列宽，
    /// 岛组（末位、旧两列行）不在此口径内。</summary>
    private UIElement BuildComponentCenterHeader()
    {
        var header = new Grid { ColumnSpacing = 10 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170, GridUnitType.Pixel) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160, GridUnitType.Pixel) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        foreach (var (column, text) in new[] { (1, UiStrings.PageCenterColComponent), (2, UiStrings.PageCenterColDesktop), (3, UiStrings.PageCenterColIsland), (4, UiStrings.PageCenterColSettings) })
        {
            var cell = new TextBlock
            {
                Text = text,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
            };
            Grid.SetColumn(cell, column);
            header.Children.Add(cell);
        }
        header.Padding = new Thickness(0, 2, 0, 2);
        return header;
    }

    /// <summary>组件中心单行（SET-UX-04，2026-11-24 原型落地批2）：四列「组件 | 桌面 | 悬浮岛 | 设置」。
    /// 桌面/悬浮岛两列由 Core ComponentPlacement 单源判定（镜像 L0 宿主过滤链与岛渲染口径），
    /// 状态主行按三档配色（绿=在位 / 灰=未就位 / 琥珀=需处理）+ 阻挡原因小字——组件中心行与桌面
    /// 实况共用同一判定，不再各说各话。勾选框仍是全局显隐恢复入口（component-center-{id} 锚不变）；
    /// 设置列：编辑样式（样式中心）/ 加入悬浮岛（白名单尾插，落库后岛列就地刷新）/ 打开数据来源
    /// （来源已停用时直达模块页）。副题钉选态/隐藏态改由两列状态承接（不再重复一行文字）。</summary>
    private UIElement BuildComponentCenterRow(ComponentCenterItem item)
    {
        var widget = _runtime.Config.Widgets.FirstOrDefault(w => w.Id == item.WidgetId);
        if (widget is null)
        {
            return BuildVirtualCenterRow(item); // 岛虚拟环/条不占桌面、不走去向判定（旧两列口径保留）
        }

        var app = _runtime.Config.App;
        var descriptor = AllWidgetDescriptors().FirstOrDefault(d => d.Type == widget.Type);
        var connection = _runtime.Config.Connections.FirstOrDefault(c => c.Id == widget.ConnectionId);
        var desktop = ComponentPlacement.DescribeDesktop(widget, descriptor, app,
            connectionEnabled: connection?.Enabled ?? true, // 缺连接不拦（宿主同口径，不算停用）
            numericFloatingEnabled: app.NumericFloatingEnabled,
            floatingMode: string.Equals(app.PinDisplayMode, "floating", StringComparison.OrdinalIgnoreCase));
        var islandOn = StatusBarMode.Read(app) == StatusBarMode.Island;
        var islandRank = app.IslandComponents.IndexOf(item.WidgetId) + 1;
        var island = ComponentPlacement.DescribeIsland(app, item.WidgetId, islandOn, islandRank);

        // 列0：全局显隐勾选（隐藏=全载体消失 + 退出聚合；取消隐藏即恢复）
        var toggle = new CheckBox
        {
            IsChecked = !ComponentCenterCatalog.IsHidden(app, item.WidgetId),
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, $"component-center-{item.WidgetId}");

        // 列1：组件（显示名 + 类型键 · 来源）
        var label = new TextBlock
        {
            Text = item.Label,
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.TextPrimary()),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var subtitle = new TextBlock
        {
            Text = $"{WidgetTypeNames.Of(item.TypeName)} · {(connection is null ? UiStrings.PageCenterNoSource : UiStrings.NavModuleName(connection.Type))}",
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var textColumn = new StackPanel { Spacing = 2 };
        textColumn.Children.Add(label);
        textColumn.Children.Add(subtitle);

        // 列2/3：桌面 / 悬浮岛（状态主行 + 原因小字；TextWrapping 保证长原因不被截断）
        var desktopText = new TextBlock
        {
            Text = ComponentPlacement.DesktopLabel(desktop.State),
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(PlacementStateColor(desktop.State)),
            TextWrapping = TextWrapping.Wrap,
        };
        var desktopNote = new TextBlock
        {
            Text = desktop.Note,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
            TextWrapping = TextWrapping.Wrap,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(desktopText, $"component-desktop-state-{item.WidgetId}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(desktopNote, $"component-desktop-note-{item.WidgetId}");
        var desktopColumn = new StackPanel { Spacing = 2 };
        desktopColumn.Children.Add(desktopText);
        desktopColumn.Children.Add(desktopNote);

        var islandText = new TextBlock
        {
            Text = ComponentPlacement.IslandLabel(island.State),
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(PlacementStateColor(island.State)),
            TextWrapping = TextWrapping.Wrap,
        };
        var islandNote = new TextBlock
        {
            Text = island.Note,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
            TextWrapping = TextWrapping.Wrap,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(islandText, $"component-island-state-{item.WidgetId}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(islandNote, $"component-island-note-{item.WidgetId}");
        var islandColumn = new StackPanel { Spacing = 2 };
        islandColumn.Children.Add(islandText);
        islandColumn.Children.Add(islandNote);

        // 列4：设置（编辑样式恒有；未上岛补「加入悬浮岛」；来源显式停用补「打开数据来源」直达模块页）
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Top };
        var styleButton = new Button { Content = UiStrings.PageCenterEditStyle, Padding = new Thickness(8, 2, 8, 2) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(styleButton, $"component-style-{item.WidgetId}");
        styleButton.Click += (_, _) => OpenComponentStyleCenter(widget);
        actions.Children.Add(styleButton);
        if (island.State != ComponentPlacement.IslandOnboarded)
        {
            var onboardButton = new Button { Content = UiStrings.PageCenterJoinIsland, Padding = new Thickness(8, 2, 8, 2) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(onboardButton, $"component-onboard-{item.WidgetId}");
            onboardButton.Click += (_, _) =>
            {
                SaveIslandOnboard(item.WidgetId, onboarded: true);
                // 岛列就地刷新（不重建整页）：上岛后重跑 DescribeIsland 同一判定源
                var rank = app.IslandComponents.IndexOf(item.WidgetId) + 1;
                var refreshed = ComponentPlacement.DescribeIsland(app, item.WidgetId,
                    StatusBarMode.Read(app) == StatusBarMode.Island, rank);
                islandText.Text = ComponentPlacement.IslandLabel(refreshed.State);
                islandText.Foreground = new SolidColorBrush(PlacementStateColor(refreshed.State));
                islandNote.Text = refreshed.Note;
                actions.Children.Remove(onboardButton);
            };
            actions.Children.Add(onboardButton);
        }
        if (connection is { Enabled: false })
        {
            var sourceButton = new Button { Content = UiStrings.PageCenterOpenSource, Padding = new Thickness(8, 2, 8, 2) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(sourceButton, $"component-source-{item.WidgetId}");
            // 模块键=组件类型前缀（与 ModuleDescriptors「前缀=连接类型」约定同源）
            sourceButton.Click += (_, _) => OpenModule(widget.Type.Split('.')[0]);
            actions.Children.Add(sourceButton);
        }

        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170, GridUnitType.Pixel) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160, GridUnitType.Pixel) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(toggle, 0);
        Grid.SetColumn(textColumn, 1);
        Grid.SetColumn(desktopColumn, 2);
        Grid.SetColumn(islandColumn, 3);
        Grid.SetColumn(actions, 4);
        row.Children.Add(toggle);
        row.Children.Add(textColumn);
        row.Children.Add(desktopColumn);
        row.Children.Add(islandColumn);
        row.Children.Add(actions);
        row.Padding = new Thickness(0, 2, 0, 2);

        // 先取 IsChecked 再挂事件（构造期赋值不触发写路径；用户点击才落库）
        toggle.Checked += (_, _) => SaveComponentVisibility(item.WidgetId, visible: true);
        toggle.Unchecked += (_, _) => SaveComponentVisibility(item.WidgetId, visible: false);
        return row;
    }

    /// <summary>岛虚拟环/条行（旧两列口径）：不占桌面、不走去向判定，勾选显隐直读（行为不变）。</summary>
    private UIElement BuildVirtualCenterRow(ComponentCenterItem item)
    {
        var hidden = ComponentCenterCatalog.IsHidden(_runtime.Config.App, item.WidgetId);
        var toggle = new CheckBox
        {
            IsChecked = !hidden,
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, $"component-center-{item.WidgetId}");

        var label = new TextBlock
        {
            Text = item.Label,
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.TextPrimary()),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var subtitle = new TextBlock
        {
            Text = $"{WidgetTypeNames.Of(item.TypeName)}{(hidden ? UiStrings.PageCenterHiddenSuffix : "")}",
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var textColumn = new StackPanel { Spacing = 2 };
        textColumn.Children.Add(label);
        textColumn.Children.Add(subtitle);

        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(toggle, 0);
        Grid.SetColumn(textColumn, 1);
        row.Children.Add(toggle);
        row.Children.Add(textColumn);
        row.Padding = new Thickness(0, 2, 0, 2);

        // 先取 IsChecked 再挂事件（构造期赋值不触发写路径；用户点击才落库）
        toggle.Checked += (_, _) => SaveComponentVisibility(item.WidgetId, visible: true);
        toggle.Unchecked += (_, _) => SaveComponentVisibility(item.WidgetId, visible: false);
        return row;
    }

    // 列2/3 状态短句走 Core ComponentPlacement.DesktopLabel/IslandLabel 单源（placement.label.*，I18N-SETTINGS-1 批 4）；
    // 完整原因由行内小字（PlacementReport.Note）承接。

    /// <summary>去向状态三档配色：绿=在位（桌面已显示/已上岛），琥珀=需处理（隐藏/来源停用/不支持），
    /// 灰=未就位但属正常可配置态（未钉选/未上岛/岛未启用/溢出）。</summary>
    private static global::Windows.UI.Color PlacementStateColor(string state) => state switch
    {
        ComponentPlacement.DesktopShown or ComponentPlacement.IslandOnboarded => ThemeColors.StatusOk(),
        ComponentPlacement.DesktopGlobalHidden or ComponentPlacement.DesktopSourceDisabled
            or ComponentPlacement.DesktopUnsupported or ComponentPlacement.IslandHidden => ThemeColors.StatusWarn(),
        _ => ThemeColors.TextSecondary(),
    };

    /// <summary>组件中心显隐落库（设置页唯一写入口）：Core SetVisible 单源改集 → SaveApp → PinsChanged
    /// 联动（App 侧既有路径重挂 L0 两宿主 ReloadTiles，隐藏/恢复即时生效）。</summary>
    private void SaveComponentVisibility(string widgetId, bool visible)
    {
        ComponentCenterCatalog.SetVisible(_runtime.Config.App, widgetId, visible);
        _runtime.Config.SaveApp();
        PinsChanged?.Invoke();
    }

    /// <summary>岛区（ISLAND-D1..D2，2026-11-09 用户令）：岛收起态展示方式三档（单组件常驻/多组件堆叠/
    /// 徽标+轮播，落 AppConfig.IslandDisplayMode）+ 虚拟环/条显隐（既有行，勾选口径不变）+
    /// 全部真实组件的「上岛」勾选（AppConfig.IslandComponents 白名单，缺席=不上岛，列表序=上岛序）。
    /// SET-UX-02：状态条未选「顶部悬浮岛」时整块折叠（Visibility 面不动配置——白名单列表与顺序
    /// 在 config 原样保留，恢复岛后原样回来），留一行引导提示。</summary>
    private UIElement BuildIslandSection(ComponentCenterGroup group)
    {
        var panel = new StackPanel { Spacing = 4 };
        var islandOn = StatusBarMode.Read(_runtime.Config.App) == StatusBarMode.Island;

        if (!islandOn)
        {
            panel.Children.Add(Hint(UiStrings.PageIslandOffHint));
            return panel;
        }

        _islandModeBox = new ComboBox
        {
            Header = UiStrings.PageIslandModeHeader,
            Width = 260,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        foreach (var (mode, label) in new[]
        {
            (IslandDisplayPlan.ModeSingle, UiStrings.PageIslandModeSingle),
            (IslandDisplayPlan.ModeStack, UiStrings.PageIslandModeStack),
            (IslandDisplayPlan.ModeCarousel, UiStrings.PageIslandModeCarousel),
        })
        {
            _islandModeBox.Items.Add(new ComboBoxItem { Content = label, Tag = mode });
        }
        var modeIndex = IndexOfTag(_islandModeBox, _runtime.Config.App.IslandDisplayMode);
        _islandModeBox.SelectedIndex = modeIndex >= 0 ? modeIndex : 1; // 非法/缺键回堆叠（计划侧 Normalize 同口径）
        _islandModeBox.SelectionChanged += (_, _) => SaveIslandDisplayMode();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_islandModeBox, "island-display-mode");
        panel.Children.Add(_islandModeBox);

        // 虚拟环/条显隐（既有行：组件中心勾选口径不变）
        foreach (var item in group.Items)
        {
            panel.Children.Add(BuildComponentCenterRow(item));
        }

        panel.Children.Add(Hint(UiStrings.PageIslandOnboardHint));
        foreach (var item in ComponentCenterCatalog.OnboardCandidates(_runtime.Config.Widgets))
        {
            panel.Children.Add(BuildIslandOnboardRow(item));
        }
        return panel;
    }

    /// <summary>上岛勾选行（ISLAND-D2）：勾选框 + 显示名/副题（类型键 · 上岛态）。勾选变化即时落库并联动岛面。</summary>
    private UIElement BuildIslandOnboardRow(ComponentCenterItem item)
    {
        var onboarded = ComponentCenterCatalog.IslandOnboarded(_runtime.Config.App, item.WidgetId);
        var toggle = new CheckBox
        {
            IsChecked = onboarded,
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, $"island-onboard-{item.WidgetId}");

        var label = new TextBlock
        {
            Text = item.Label,
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.Label()),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var subtitle = new TextBlock
        {
            Text = $"{WidgetTypeNames.Of(item.TypeName)} · {(onboarded ? UiStrings.PlacementLabelOnboarded : UiStrings.PlacementLabelNotonboarded)}",
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var textColumn = new StackPanel { Spacing = 2 };
        textColumn.Children.Add(label);
        textColumn.Children.Add(subtitle);

        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(toggle, 0);
        Grid.SetColumn(textColumn, 1);
        row.Children.Add(toggle);
        row.Children.Add(textColumn);
        row.Padding = new Thickness(0, 2, 0, 2);

        toggle.Checked += (_, _) => SaveIslandOnboard(item.WidgetId, onboarded: true);
        toggle.Unchecked += (_, _) => SaveIslandOnboard(item.WidgetId, onboarded: false);
        return row;
    }

    /// <summary>岛展示方式落库（ISLAND-D1）：IslandDisplayMode 单源 → SaveApp → PinsChanged
    /// （App → capsule.RefreshComponents → 计划重算，即时生效）。</summary>
    private void SaveIslandDisplayMode()
    {
        _runtime.Config.App.IslandDisplayMode = TagOf(_islandModeBox) ?? IslandDisplayPlan.ModeStack;
        _runtime.Config.SaveApp();
        PinsChanged?.Invoke();
    }

    /// <summary>上岛勾选落库（ISLAND-D2）：Core SetIslandOnboarded 单源 → SaveApp → PinsChanged
    /// （同上即时生效；列表序=上岛序）。</summary>
    private void SaveIslandOnboard(string widgetId, bool onboarded)
    {
        ComponentCenterCatalog.SetIslandOnboarded(_runtime.Config.App, widgetId, onboarded);
        _runtime.Config.SaveApp();
        PinsChanged?.Invoke();
    }

    /// <summary>「关于」（master-plan §10）：版本行 + 检查更新（B-806 真比较）+ 开源许可证 + 项目主页。
    /// 三行口径：当前版本 / 远程最新版本 / 检查结果（+ 最后检查时间）。启动约 20 秒自检一次并缓存
    /// （GitHub 未认证 60 次/小时/IP），手动按钮强刷；失败一律「无法检查更新 + 时间」，不弹异常框。</summary>
    private UIElement BuildAboutSection()
    {
        var panel = new StackPanel { Spacing = 6 };
        var informational = Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        panel.Children.Add(new TextBlock
        {
            Text = UiStrings.PageAboutVersion(string.IsNullOrEmpty(informational) ? UpdateCheckService.LocalVersion() : informational),
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 148, 163, 184)),
        });
        var remoteText = new TextBlock { FontSize = DesignTokens.FontCaption, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 148, 163, 184)) };
        var verdictText = new TextBlock { FontSize = DesignTokens.FontCaption, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 148, 163, 184)) };
        var checkedText = new TextBlock { FontSize = DesignTokens.FontCaption, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 148, 163, 184)) };
        panel.Children.Add(remoteText);
        panel.Children.Add(verdictText);
        panel.Children.Add(checkedText);

        var downloadButton = AboutLinkButton(UiStrings.PageAboutOpenDownload, UpdateCheckService.DownloadPage);
        downloadButton.Visibility = Visibility.Collapsed;

        // 自更新：检测到新版本才显示「下载并安装更新」；确认后由独立 updater 进程替换文件。
        var installButton = new Button
        {
            Content = UiStrings.PageAboutInstallUpdate,
            HorizontalAlignment = HorizontalAlignment.Left,
            Visibility = Visibility.Collapsed,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(installButton, "about-install-update");
        installButton.Click += async (_, _) => await InstallUpdateAsync(installButton, verdictText, _runtime.UpdateCheck.Last);

        var checkButton = new Button { Content = UiStrings.PageAboutCheckUpdate, HorizontalAlignment = HorizontalAlignment.Left };
        checkButton.Click += async (_, _) =>
        {
            checkButton.IsEnabled = false;
            checkButton.Content = UiStrings.PageAboutChecking;
            try
            {
                Render(await _runtime.UpdateCheck.CheckAsync(force: true));
            }
            finally
            {
                checkButton.IsEnabled = true;
                checkButton.Content = UiStrings.PageAboutCheckUpdate;
            }
        };

        // SOURCES-UX：按钮 2 列等宽 Grid（原横排窄列会截掉末尾两个）；自更新按钮占第 3 行左侧。
        var links = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        for (var i = 0; i < 2; i++)
        {
            links.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        for (var i = 0; i < 3; i++)
        {
            links.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        var galleryButton = new Button { Content = UiStrings.PageCenterTitle, HorizontalAlignment = HorizontalAlignment.Left };
        galleryButton.Click += (_, _) =>
        {
            if (_gallery is null)
            {
                _gallery = new SampleGalleryWindow(_runtime, () => _gallery = null, ApplyGalleryComponent);
                _gallery.Activate();
            }
        };
        var linkButtons = new[] { checkButton, downloadButton, installButton, AboutLinkButton(UiStrings.PageAboutHomepage, "https://github.com/cuihairu/beacon"), galleryButton };
        for (var i = 0; i < linkButtons.Length; i++)
        {
            Grid.SetRow(linkButtons[i], i / 2);
            Grid.SetColumn(linkButtons[i], i % 2);
            links.Children.Add(linkButtons[i]);
        }
        panel.Children.Add(links);

        panel.Children.Add(new TextBlock
        {
            Text = UiStrings.PageAboutHint,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });

        // 构建即渲染缓存（启动自检若已完成，打开设置直接看到结论）。
        void Render(UpdateCheckOutcome? outcome)
        {
            if (outcome is null)
            {
                remoteText.Text = UiStrings.PageAboutRemoteNone;
                verdictText.Text = UiStrings.PageAboutVerdictNone;
                checkedText.Text = UiStrings.PageAboutCheckedNone;
                downloadButton.Visibility = Visibility.Collapsed;
                installButton.Visibility = Visibility.Collapsed;
                return;
            }
            remoteText.Text = UiStrings.PageAboutRemote(outcome.RemoteTag ?? "—");
            checkedText.Text = UiStrings.PageAboutCheckedAt(outcome.CheckedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture));
            verdictText.Text = outcome switch
            {
                { NetworkFailure: true } => UiStrings.PageAboutVerdictNetworkFailure(outcome.CheckedAt.ToString("HH:mm", CultureInfo.CurrentCulture)),
                { Verdict: UpdateCheck.Verdict.UpToDate } => UiStrings.PageAboutVerdictUpToDate,
                { Verdict: UpdateCheck.Verdict.UpdateAvailable } => UiStrings.PageAboutVerdictUpdateAvailable(outcome.RemoteTag ?? ""),
                _ => UiStrings.PageAboutVerdictIncomparable,
            };
            var available = outcome.Verdict == UpdateCheck.Verdict.UpdateAvailable;
            downloadButton.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            installButton.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        }
        Render(_runtime.UpdateCheck.Last);
        return panel;
    }

    /// <summary>
    /// 自更新确认与执行：ContentDialog 二次确认 → 下载校验 → 启动 updater helper → 退出本进程。
    /// 任何失败只改按钮下文字反馈，不弹异常框、不退出——用户可重试或走手动下载。
    /// </summary>
    private async Task InstallUpdateAsync(Button button, TextBlock verdict, UpdateCheckOutcome? outcome)
    {
        if (outcome?.RemoteTag is null)
        {
            verdict.Text = UiStrings.PageAboutUpdateFailed("无可用版本信息");
            return;
        }
        var tag = outcome.RemoteTag;
        var dialog = new ContentDialog
        {
            XamlRoot = _settingsRoot.XamlRoot,
            Title = UiStrings.PageAboutUpdateDialogTitle(tag),
            Content = UiStrings.PageAboutUpdateDialogContent,
            PrimaryButtonText = UiStrings.PageAboutInstallUpdate,
            CloseButtonText = UiStrings.DetailDialogCancel,
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        button.IsEnabled = false;
        button.Content = UiStrings.PageAboutUpdating;
        try
        {
            var updateService = App.Instance.Services.GetRequiredService<SelfUpdateService>();
            var result = await updateService.PrepareAsync();
            if (!result.Ready)
            {
                verdict.Text = UiStrings.PageAboutUpdateFailed(result.Error);
                return;
            }
            verdict.Text = UiStrings.PageAboutUpdateReady(tag);
            // helper 已在等待旧 PID 消失——立刻走与托盘 Exit 同款清理退出。
            App.Instance.ShutdownForUpdate();
        }
        catch (Exception ex)
        {
            _runtime.Logger?.LogWarning(ex, "自更新执行失败");
            verdict.Text = UiStrings.PageAboutUpdateFailed(ex.Message);
        }
        finally
        {
            button.IsEnabled = true;
            button.Content = UiStrings.PageAboutInstallUpdate;
        }
    }

    /// <summary>关于页外链按钮：系统默认浏览器打开（与 open.url Action 同 UseShellExecute 口径）；
    /// 打不开落运行日志不弹窗（无上下文反馈面，日志足够定位）。</summary>
    private Button AboutLinkButton(string label, string url)
    {
        var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) =>
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                _runtime.Logger?.LogWarning(exception, "关于页外链打开失败：{Url}", url);
            }
        };
        return button;
    }
    // —— SET-UX-01 单项保存（2026-11-23 用户令原型落地批1）：每个控件只写自己的字段——
    // 此前 SaveGeneral 全字段回写，预设外合法旧值（如 120 秒频率）在框里无档可选，改任意
    // 无关项（开机自启/热键/语言）都会把它洗回默认。落盘与广播面不变（SaveApp + SettingsApplied；
    // 主题构造期锁死免广播），无效值兜底沿用原口径（fail-safe 不炸设置页）。

    private void SaveHotkey()
    {
        _runtime.Config.App.Hotkey = _hotkeyBox.Text.Trim();
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke(); // 热键重注册走 ApplySettingsEffects
    }

    /// <summary>热键注册结果反馈（SET-UX-11，App 侧 ApplySettingsEffects 重挂后回调）：成功明示生效值；
    /// 失败明示原因 + 原热键仍生效 + 修复入口（上方框改完即再注册），并把框回写为实际生效值
    /// （config 已由 App 侧同步回写，框与存档一致）。窗口未开/页面未构建时静默（托盘气泡已覆盖）。</summary>
    internal void ReportHotkeyState(bool ok, string attempted, string effective)
    {
        if (_hotkeyFeedback is null)
        {
            return;
        }
        Feedback(_hotkeyFeedback, ok
            ? UiStrings.PageHotkeyOk(effective)
            : UiStrings.PageHotkeyFailed(attempted, effective),
            error: !ok);
        if (!ok)
        {
            _hotkeyBox.Text = effective;
        }
    }

    private void SaveStartup()
    {
        _runtime.Config.App.LaunchOnStartup = _startupToggle.IsOn;
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke(); // 自启对齐走 ApplySettingsEffects → StartupService.SyncWith
    }

    // BEACON-THEME-002：SaveTheme 已迁「外观」页卡片驱动（SettingsWindow.Appearance.cs
    // SaveThemeFromCard），同一段两段广播链不变——此处原 combo 路径随 _themeBox 一并退役。

    private void SaveLanguage()
    {
        _runtime.Config.App.Language = TagOf(_languageBox) ?? "";
        UiStrings.SetLanguage(_runtime.Config.App.Language); // 语言切换即时广播（同值幂等）；看板/托盘下次取词即新语言
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke();
    }

    private void SavePoll()
    {
        _runtime.Config.App.PollIntervalSeconds = int.TryParse(TagOf(_pollBox), NumberStyles.Integer, CultureInfo.InvariantCulture, out var pollSeconds) && pollSeconds > 0 ? pollSeconds : 0;
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke(); // 频率变更重建调度走 ApplySettingsEffects（未变不动，避免全量重拉）
    }

    /// <summary>V2-GENERAL-1：省电时减少刷新落库（偏好字段；运行时拉长间隔由 WidgetHost 读本字段实现）。</summary>
    private void SaveLowPowerPolling()
    {
        _runtime.Config.App.LowPowerReducePolling = _lowPowerToggle.IsOn;
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke(); // 重建调度让省电档下一拍即为新间隔
    }
    // —— 导入导出（B-802）：五份配置单文件（含自定义动作）；secrets 绝不入包，导入后按 credentialRef 提示重录 ——

    private FrameworkElement BuildImportExportSection()
    {
        var export = new Button { Content = UiStrings.PageIoExport };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(export, "export-config-button"); // UIA 取证/搜索跳转锚（SET-UX-08）
        export.Click += async (_, _) => await ExportAsync();
        var import = new Button { Content = UiStrings.PageIoImport };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(import, "import-config-button"); // UIA 取证/搜索跳转锚（SET-UX-08）
        import.Click += async (_, _) => await ImportAsync();
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { export, import } });
        panel.Children.Add(new TextBlock
        {
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            Text = UiStrings.PageIoHint,
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(_importFeedback = new TextBlock { FontSize = DesignTokens.FontBody, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)), TextWrapping = TextWrapping.Wrap });
        return panel;
    }

    private async Task ExportAsync()
    {
        var picker = new FileSavePicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.SuggestedFileName = $"beacon-config-{DateTimeOffset.Now:yyyyMMdd-HHmm}";
        picker.FileTypeChoices.Add("JSON", new List<string> { ".json" });
        var file = await picker.PickSaveFileAsync();
        if (file is null)
        {
            return;
        }
        try
        {
            new ImportExport(_runtime.Config).Export(file.Path);
            Feedback(_importFeedback, UiStrings.PageIoExported(file.Path), error: false);
        }
        catch (Exception exception)
        {
            Feedback(_importFeedback, UiStrings.PageIoExportFailed(exception.Message), error: true);
        }
    }

    private async Task ImportAsync()
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add(".json");
        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }
        try
        {
            var result = new ImportExport(_runtime.Config).Import(file.Path);
            RebuildConnections();
            RebuildWidgets();
            RefreshWidgetConnectionOptions();
            RebuildActionList(); // 动作库随包替换（null 守卫：高级页未构建则跳过）
            var reentry = result.CredentialRefs.Count > 0
                ? UiStrings.PageIoImportReentry(string.Join(UiStrings.PageIoRefSeparator, result.CredentialRefs))
                : "";
            Feedback(_importFeedback, UiStrings.PageIoImported(result.Connections, result.Widgets, result.Pins, result.Actions, reentry), error: false);
            PinsChanged?.Invoke(); // 组件集变化 → L0 重建
            SettingsApplied?.Invoke(); // 通用设置也随包变了 → 热键/自启/胶囊对齐
        }
        catch (Exception exception)
        {
            Feedback(_importFeedback, UiStrings.PageIoImportFailed(exception.Message), error: true);
        }
    }
}
