using System.Globalization;
using Beacon.App.Services; // DesignTokens（字号/圆角令牌，Beacon.App.Services 命名空间）
using Beacon.Core.Services; // StatusBarMode / UiStrings（SET-UX-02 单源）
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Beacon.App.Windows;

/// <summary>
/// 「桌面显示」页（SET-UX-02/03，2026-11-23 用户令原型落地批1，原型 docs/design/settings-redesign/01-desktop.png）：
/// <list type="bullet">
/// <item>桌面状态条三选一（关闭/右下角胶囊/顶部悬浮岛，各配位置示意）：StatusBarMode.Core 单源投影
/// 两个旧字段（岛优先、胶囊其次）成组保存——此前常规页与组件中心两处开关分管两字段，
/// 关岛可能露出右下角胶囊；本页是唯一入口，旧配置四组合零迁移可读。</item>
/// <item>窗口与看板区：桌面组件布局（PinDisplayMode，重启生效）/ 在桌面显示数值和额度
/// （NumericFloatingEnabled——它同时闸集中面板与独立窗的数值类组件，原「悬浮框」总开关正名）/
/// 允许打开看板（BoardEnabled，提示当前热键与入口）/ 窗口不透明度（UiOpacity，百分比读数）/
/// 面板贴边时收起（EdgeCollapseEnabled，注明只作用于集中面板）。</item>
/// </list>
/// 全部写点 SaveApp + SettingsApplied 广播（设置即生效，2026-11-15 用户令面）；布局下拉按既有
/// PinDisplayMode 语义标「重启后生效」不广播即时面（ApplySettingsEffects 不重建宿主形态）。
/// </summary>
internal sealed partial class SettingsWindow
{
    private UIElement BuildDesktopPage()
    {
        var page = PageShell();
        var openStage = new Button { Content = UiStrings.PageDesktopOpenStage };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(openStage, "desktop-open-stage");
        openStage.Click += (_, _) => OpenDesktopStage();
        page.Children.Add(V2PageHead(UiStrings.PageDesktopTitle, UiStrings.PageDesktopSubtitle, openStage));

        var mode = StatusBarMode.Read(_runtime.Config.App);
        // —— 桌面状态条：三选一 + 位置示意（读投影岛优先/胶囊其次，选档成组保存）——
        // 分区头按档说明取原型 JS:602 的 modeText，与卡片副题各司其职，避免与选中卡副题重复。
        page.Children.Add(V2SectionHead(UiStrings.PageDesktopStatusBarTitle, mode == StatusBarMode.Off
            ? UiStrings.PageDesktopStatusModeOffText
            : mode == StatusBarMode.Capsule ? UiStrings.PageDesktopStatusModeCapsuleText : UiStrings.PageDesktopStatusModeIslandText));
        _statusBarOff = BuildStatusBarChoice("status-bar-off", UiStrings.PageDesktopStatusOffTitle, UiStrings.PageDesktopStatusOffSubtitle, StatusBarMonitorDemo(StatusBarMode.Off), mode == StatusBarMode.Off);
        _statusBarCapsule = BuildStatusBarChoice("status-bar-capsule", UiStrings.PageDesktopStatusCapsuleTitle, UiStrings.PageDesktopStatusCapsuleSubtitle, StatusBarMonitorDemo(StatusBarMode.Capsule), mode == StatusBarMode.Capsule);
        _statusBarIsland = BuildStatusBarChoice("status-bar-island", UiStrings.PageDesktopStatusIslandTitle, UiStrings.PageDesktopStatusIslandSubtitle, StatusBarMonitorDemo(StatusBarMode.Island), mode == StatusBarMode.Island);
        // 先取投影态再挂事件（构造期赋值不触发写路径；用户点选才落库——SET-UX-01 页面构造零写入）
        if (mode == StatusBarMode.Capsule)
        {
            _statusBarCapsule.IsChecked = true;
        }
        else if (mode == StatusBarMode.Island)
        {
            _statusBarIsland.IsChecked = true;
        }
        else
        {
            _statusBarOff.IsChecked = true;
        }
        _statusBarOff.Checked += (_, _) => SaveStatusBarMode(StatusBarMode.Off);
        _statusBarCapsule.Checked += (_, _) => SaveStatusBarMode(StatusBarMode.Capsule);
        _statusBarIsland.Checked += (_, _) => SaveStatusBarMode(StatusBarMode.Island);
        // SOURCES-UX：三档状态条等宽 Grid（原横排按内容宽度不一）
        var choices = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < 3; i++)
        {
            choices.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        var statusChoices = new[] { _statusBarOff, _statusBarCapsule, _statusBarIsland };
        for (var i = 0; i < statusChoices.Length; i++)
        {
            Grid.SetColumn(statusChoices[i], i);
            choices.Children.Add(statusChoices[i]);
        }
        page.Children.Add(choices);

        // —— V2-DESKTOP-1「组件放在哪里」：真实 WidgetConfig 清单 + ComponentPlacement 桌面/岛判定 ——
        page.Children.Add(V2SectionHead(UiStrings.PageDesktopPlacement, UiStrings.PageDesktopPlacementNote));
        page.Children.Add(BuildDesktopPlacementTable());

        // —— 窗口与看板：原型一张卡里按形态摆真正用得上的行 ——
        var island = mode == StatusBarMode.Island;
        var windowRows = new List<FrameworkElement>();

        if (island)
        {
            _desktopLayoutBox = new ComboBox { Width = 220 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_desktopLayoutBox, "desktop-layout-box");
            foreach (var item in new[] { ("panel", UiStrings.PageDesktopLayoutPanel), ("floating", UiStrings.PageDesktopLayoutFloating) })
            {
                var layoutItem = new ComboBoxItem { Content = item.Item2, Tag = item.Item1 };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(layoutItem, $"layout-{item.Item1}");
                _desktopLayoutBox.Items.Add(layoutItem);
            }
            _desktopLayoutBox.SelectedIndex = IndexOfTag(_desktopLayoutBox, _runtime.Config.App.PinDisplayMode);
            _desktopLayoutBox.SelectionChanged += (_, _) => SavePinDisplayMode();
            windowRows.Add(V2Row(UiStrings.PageDesktopLayoutHeader, UiStrings.PageDesktopLayoutHint, _desktopLayoutBox, V2Chip(UiStrings.PageDesktopRestartHint)));

            _numericFloatingToggle = new ToggleSwitch { IsOn = _runtime.Config.App.NumericFloatingEnabled };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_numericFloatingToggle, "numeric-floating-toggle");
            _numericFloatingToggle.Toggled += (_, _) => SaveNumericFloating();
            windowRows.Add(V2Row(UiStrings.PageDesktopNumericHeader, UiStrings.PageDesktopNumericHint, _numericFloatingToggle));
        }
        else
        {
            _desktopLayoutBox = null!;
            _numericFloatingToggle = null!;
        }

        _boardToggle = new ToggleSwitch { IsOn = _runtime.Config.App.BoardEnabled };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_boardToggle, "board-toggle");
        _boardToggle.Toggled += (_, _) => SaveBoardEnabled();
        var boardHotkey = string.IsNullOrWhiteSpace(_runtime.Config.App.Hotkey) ? "Ctrl+Alt+B" : _runtime.Config.App.Hotkey;
        windowRows.Add(V2Row(UiStrings.PageDesktopBoardHeader, UiStrings.PageDesktopBoardHint(boardHotkey), _boardToggle));

        if (mode != StatusBarMode.Off)
        {
            _desktopOpacityValue = new TextBlock
            {
                Text = $"{(int)Math.Round(Math.Clamp(_runtime.Config.App.UiOpacity, 0.2, 1.0) * 100)}%",
                FontSize = DesignTokens.FontBody,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _desktopOpacitySlider = new Slider
            {
                Minimum = 0.2,
                Maximum = 1.0,
                StepFrequency = 0.05,
                Value = Math.Clamp(_runtime.Config.App.UiOpacity, 0.2, 1.0),
                Width = 200,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_desktopOpacitySlider, "desktop-opacity-slider");
            _desktopOpacitySlider.ValueChanged += (_, _) => SaveDesktopOpacity();
            var opacityControl = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
            opacityControl.Children.Add(_desktopOpacitySlider);
            opacityControl.Children.Add(_desktopOpacityValue);
            windowRows.Add(V2Row(UiStrings.PageDesktopOpacityHeader, UiStrings.PageDesktopOpacityHint, opacityControl));
        }
        else
        {
            _desktopOpacitySlider = null!;
            _desktopOpacityValue = null!;
        }

        if (island)
        {
            _edgeCollapseToggle = new ToggleSwitch { IsOn = _runtime.Config.App.EdgeCollapseEnabled };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_edgeCollapseToggle, "edge-collapse-toggle");
            _edgeCollapseToggle.Toggled += (_, _) => SaveEdgeCollapse();
            windowRows.Add(V2Row(UiStrings.PageDesktopEdgeCollapseTitle, UiStrings.PageDesktopEdgeHint, _edgeCollapseToggle));
        }
        else
        {
            _edgeCollapseToggle = null!;
        }

        page.Children.Add(V2SectionHead(UiStrings.PageDesktopWindowsTitle, UiStrings.PageDesktopWindowsNote));
        page.Children.Add(V2Card(windowRows.ToArray()));
        page.Children.Add(new TextBlock
        {
            Text = island ? UiStrings.PageDesktopIslandAllAvailable : mode == StatusBarMode.Capsule
                ? UiStrings.PageDesktopHiddenCapsule : UiStrings.PageDesktopHiddenOff,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(island ? ThemeColors.StatusOk() : ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0),
        });

        return page;
    }

    /// <summary>桌面列状态色：已显示=绿，未钉选=中性，来源停用/隐藏/不支持/数值被总开关关掉=琥珀。</summary>
    private static V2ChipTone DesktopPlacementTone(string state) => state switch
    {
        ComponentPlacement.DesktopShown => V2ChipTone.Good,
        ComponentPlacement.DesktopUnpinned => V2ChipTone.Neutral,
        _ => V2ChipTone.Warn,
    };

    /// <summary>V2-DESKTOP-1「组件放在哪里」表：真实组件清单，桌面/悬浮岛两列由 ComponentPlacement
    /// 单源判定（与组件中心行同口径），第三列直达组件样式/数据来源；不重复勾选入口（显隐在组件中心）。</summary>
    private UIElement BuildDesktopPlacementTable()
    {
        var app = _runtime.Config.App;
        var islandOn = StatusBarMode.Read(app) == StatusBarMode.Island;
        var items = ComponentCenterCatalog.Group(_runtime.Config.Widgets)
            .Where(g => g.Key != ComponentCenterCatalog.CategoryIsland)
            .SelectMany(g => g.Items)
            .Where(item => _runtime.Config.Widgets.Any(w => w.Id == item.WidgetId))
            .ToList();
        if (items.Count == 0)
        {
            return V2Card(V2Row(UiStrings.PageDesktopPlacement, UiStrings.PageDesktopPlacementEmpty, new TextBlock { Text = "—" }));
        }

        var rows = new List<FrameworkElement[]>();
        foreach (var item in items)
        {
            var widget = _runtime.Config.Widgets.First(w => w.Id == item.WidgetId);
            var descriptor = AllWidgetDescriptors().FirstOrDefault(d => d.Type == widget.Type);
            var connection = _runtime.Config.Connections.FirstOrDefault(c => c.Id == widget.ConnectionId);
            var desktop = ComponentPlacement.DescribeDesktop(widget, descriptor, app,
                connectionEnabled: connection?.Enabled ?? true,
                numericFloatingEnabled: app.NumericFloatingEnabled,
                floatingMode: string.Equals(app.PinDisplayMode, "floating", StringComparison.OrdinalIgnoreCase));
            var island = ComponentPlacement.DescribeIsland(app, item.WidgetId, islandOn,
                app.IslandComponents.IndexOf(item.WidgetId) + 1);

            var label = new StackPanel { Spacing = 2 };
            label.Children.Add(new TextBlock { Text = item.Label, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            label.Children.Add(new TextBlock
            {
                Text = connection is null ? UiStrings.PageDesktopPlacementSourceMissing : UiStrings.NavModuleName(connection.Type),
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            });

            FrameworkElement islandCell;
            var onboarded = app.IslandComponents.Contains(item.WidgetId);
            if (island.Shown)
            {
                islandCell = V2Chip(ComponentPlacement.IslandLabel(island.State), V2ChipTone.Good);
            }
            else if (!islandOn)
            {
                // 岛未启用时「加入悬浮岛」点了不会有任何可见效果——给状态 chip，不给死链接。
                islandCell = V2Chip(
                    onboarded ? UiStrings.PageDesktopPlacementAddedIslandOff : UiStrings.PageDesktopPlacementNotAdded,
                    onboarded ? V2ChipTone.Warn : V2ChipTone.Neutral);
            }
            else if (island.State == ComponentPlacement.IslandOverflows || island.State == ComponentPlacement.IslandHidden)
            {
                islandCell = V2Chip(ComponentPlacement.IslandLabel(island.State), V2ChipTone.Warn);
            }
            else
            {
                var add = new HyperlinkButton { Content = UiStrings.PageDesktopPlacementAddIsland, FontSize = DesignTokens.FontCaption + 1 };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(add, $"desktop-add-island-{item.WidgetId}");
                var capturedId = item.WidgetId;
                add.Click += (_, _) => AddWidgetToIsland(capturedId);
                islandCell = add;
            }

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            var styleLink = new HyperlinkButton { Content = UiStrings.PageDesktopPlacementEditStyle, FontSize = DesignTokens.FontCaption + 1 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(styleLink, $"desktop-edit-style-{item.WidgetId}");
            var captured = item.WidgetId;
            styleLink.Click += (_, _) => OpenWidgetStyle(captured);
            actions.Children.Add(styleLink);
            if (connection is null || !connection.Enabled)
            {
                var sourceLink = new HyperlinkButton { Content = UiStrings.PageDesktopPlacementOpenSource, FontSize = DesignTokens.FontCaption + 1 };
                sourceLink.Click += (_, _) => OpenSourcesService(connection?.Type ?? "http");
                actions.Children.Add(sourceLink);
            }

            rows.Add([
                label,
                V2Chip(ComponentPlacement.DesktopLabel(desktop.State), DesktopPlacementTone(desktop.State)),
                islandCell,
                actions,
            ]);
        }

        return V2Table(
            [new GridLength(1, GridUnitType.Star), new GridLength(110, GridUnitType.Pixel), new GridLength(130, GridUnitType.Pixel), GridLength.Auto],
            [UiStrings.PageCenterColComponent, UiStrings.PageCenterColDesktop, UiStrings.PageCenterColIsland, ""],
            rows,
            narrow: IsNarrowPane());
    }

    /// <summary>V2-STAGE-1：打开桌面实况窗口（5 视图，真数据）；已开则前置（单例）。</summary>
    private void OpenDesktopStage()
    {
        _stageWindow ??= new DesktopStageWindow(_runtime, _focusWidgetId);
        _stageWindow.Activate();
    }

    /// <summary>加入悬浮岛（白名单尾插，落库 + PinsChanged + 本页重建刷新岛列）。</summary>
    private void AddWidgetToIsland(string widgetId)
    {
        if (!_runtime.Config.App.IslandComponents.Contains(widgetId))
        {
            _runtime.Config.App.IslandComponents.Add(widgetId);
            _runtime.Config.SaveApp();
            PinsChanged?.Invoke();
        }
        var offset = _rightHost.VerticalOffset;
        _rightHost.Content = BuildDesktopPage();
        _rightHost.UpdateLayout();
        _rightHost.ChangeView(null, offset, null, true);
    }

    /// <summary>直达组件样式页（V2-NAV-1：切左栏到 style 并带入组件焦点，原型 data-go=style）。</summary>
    private void OpenWidgetStyle(string widgetId)
    {
        _focusWidgetId = widgetId;
        var style = _modules.FirstOrDefault(m => m.Key == "style");
        if (style is not null)
        {
            SelectModule(style);
        }
    }

    /// <summary>状态条选项卡：单选 + 位置示意（显示器小图）+ 名称 + 副题（原型 choice 卡等价物）。</summary>
    private Microsoft.UI.Xaml.Controls.RadioButton BuildStatusBarChoice(string automationId, string title, string subtitle, UIElement demo, bool selected)
    {
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new Border
        {
            Height = 56,
            CornerRadius = DesignTokens.RadiusInner,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8),
            Child = demo,
        });
        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(ThemeColors.Label()),
        });
        content.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });

        var radio = new Microsoft.UI.Xaml.Controls.RadioButton
        {
            Content = content,
            Padding = new Thickness(10),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = SelectedCardBackground(selected),
            BorderBrush = new SolidColorBrush(selected ? ThemeColors.Brand() : ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1), // 选中态靠底色+品牌描边，不靠加粗（否则内容横向跳 1px）
            CornerRadius = DesignTokens.RadiusCard,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(radio, automationId);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(radio, title);
        return radio;
    }

    /// <summary>位置示意：浅色显示器轮廓 + 底部支架线，off=空屏、capsule=右下角品牌胶囊、island=顶部居中岛块。
    /// 与原型 .monitor / .monitor::after / .capsule / .island 同构——之前把整块屏幕画成深色、岛块也是深色，
    /// 三个预览都像黑方块，用户反馈「很怪」；这里回到原型的可辨显示器语言。</summary>
    private UIElement StatusBarMonitorDemo(string mode)
    {
        var monitor = new Grid { Width = 92, Height = 40 };
        monitor.Children.Add(new Border
        {
            Background = new SolidColorBrush(ThemeColors.Surface()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
        });
        // 显示器支架：原型 .monitor:after，三档共有，一眼认出这是屏幕而不是手机/黑块。
        monitor.Children.Add(new Border
        {
            Width = 30,
            Height = 2,
            CornerRadius = new CornerRadius(1),
            Background = new SolidColorBrush(ThemeColors.TextTertiary()),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 4),
        });
        if (mode == StatusBarMode.Capsule)
        {
            // 右下角胶囊点：品牌色，贴右下但避开支架线。
            monitor.Children.Add(new Border
            {
                Width = 22,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(ThemeColors.Brand()),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 8, 7),
            });
        }
        else if (mode == StatusBarMode.Island)
        {
            // 顶部居中岛块：深色墨色，浅色屏上清晰可辨。
            monitor.Children.Add(new Border
            {
                Width = 29,
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = new SolidColorBrush(ThemeColors.Label()),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 3, 0, 0),
            });
        }
        return monitor;
    }

    // —— 桌面显示页落库（全部 SaveApp + SettingsApplied 广播；布局下拉除外——重启生效面） ——

    /// <summary>状态条选档（SET-UX-02）：StatusBarMode 成组保存两旧字段 → 广播（EnsureCapsule/Close、
    /// SetIslandMode 形态切换走既有 ApplySettingsEffects，即时生效）。SET-UX-ROW-3：切档后「窗口与看板」
    /// 区的显隐随档变，故重建本页——延后一拍（EnqueueGuarded）出 Checked 事件后再换树，事件返回途中
    /// 拆树会拆掉正在派发的 radio；滚动位还原、焦点回新档 radio（旧焦点控件已随旧树拆掉）。</summary>
    private void SaveStatusBarMode(string mode)
    {
        StatusBarMode.Apply(_runtime.Config.App, mode);
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke();
        var offset = _rightHost.VerticalOffset;
        this.DispatcherQueue.EnqueueGuarded(() =>
        {
            _rightHost.Content = BuildDesktopPage();
            _rightHost.UpdateLayout();
            _rightHost.ChangeView(null, offset, null, true);
            FocusStatusBarRadio(mode);
        });
    }

    /// <summary>切档重建后把焦点还给新档的选档 radio（用户下一击就是点别的档，焦点不丢）。</summary>
    private void FocusStatusBarRadio(string mode)
    {
        var target = mode switch
        {
            StatusBarMode.Island => _statusBarIsland,
            StatusBarMode.Capsule => _statusBarCapsule,
            _ => _statusBarOff,
        };
        target?.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
    }

    /// <summary>桌面组件布局（SET-UX-03①）：PinDisplayMode 原字段，重启生效（UI 已标注；不广播即时面）。
    /// 命名避让 ComponentStyles.cs 既有 SaveDesktopLayout（组件实例布局保存器，partial 同类）。</summary>
    private void SavePinDisplayMode()
    {
        _runtime.Config.App.PinDisplayMode = TagOf(_desktopLayoutBox) ?? "panel";
        _runtime.Config.SaveApp();
    }

    /// <summary>数值总开关（SET-UX-03①）：NumericFloatingEnabled 原字段 → 广播（两宿主 ReloadTiles 即时面）。</summary>
    private void SaveNumericFloating()
    {
        _runtime.Config.App.NumericFloatingEnabled = _numericFloatingToggle.IsOn;
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke();
    }

    /// <summary>允许打开看板（SET-UX-03②）：BoardEnabled 原字段 → 广播（已开即收走 ApplySettingsEffects → quickPanel.Hide）。</summary>
    private void SaveBoardEnabled()
    {
        _runtime.Config.App.BoardEnabled = _boardToggle.IsOn;
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke();
    }

    /// <summary>窗口不透明度（SET-UX-03③）：UiOpacity 原字段 → 广播（四类悬浮面 ApplyOpacity 即时面）；
    /// 百分比读数同帧刷新。</summary>
    private void SaveDesktopOpacity()
    {
        _runtime.Config.App.UiOpacity = _desktopOpacitySlider.Value;
        _desktopOpacityValue.Text = $"{(int)Math.Round(_desktopOpacitySlider.Value * 100)}%";
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke();
    }

    /// <summary>贴边收起（SET-UX-03③）：EdgeCollapseEnabled 原字段 → 广播（已收起的 ApplyEdgeCollapseSetting 立刻弹回）。</summary>
    private void SaveEdgeCollapse()
    {
        _runtime.Config.App.EdgeCollapseEnabled = _edgeCollapseToggle.IsOn;
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke();
    }
}
