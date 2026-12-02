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
        // V2-DESKTOP-1：页头 + 「看实际效果」（桌面实况预览入口，原型 data-open-stage）
        var head = new Grid { ColumnSpacing = 12 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var headText = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        headText.Children.Add(new TextBlock { Text = UiStrings.PageDesktopTitle, FontSize = DesignTokens.FontDisplay, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        headText.Children.Add(Hint(UiStrings.PageDesktopSubtitle));
        Grid.SetColumn(headText, 0);
        head.Children.Add(headText);
        var openStage = new Button { Content = UiStrings.PageDesktopOpenStage, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(openStage, "desktop-open-stage");
        openStage.Click += (_, _) => OpenDesktopStage(); // V2-STAGE-1 桌面实况（浮游岛等 5 视图）
        Grid.SetColumn(openStage, 1);
        head.Children.Add(openStage);
        page.Children.Add(head);

        // —— 桌面状态条：三选一 + 位置示意（读投影岛优先/胶囊其次，选档成组保存）——
        page.Children.Add(SectionTitle(UiStrings.PageDesktopStatusBarTitle));
        var mode = StatusBarMode.Read(_runtime.Config.App);
        _statusBarOff = BuildStatusBarChoice("status-bar-off", UiStrings.PageDesktopStatusOffTitle, UiStrings.PageDesktopStatusOffSubtitle, StatusBarMonitorDemo(StatusBarMode.Off));
        _statusBarCapsule = BuildStatusBarChoice("status-bar-capsule", UiStrings.PageDesktopStatusCapsuleTitle, UiStrings.PageDesktopStatusCapsuleSubtitle, StatusBarMonitorDemo(StatusBarMode.Capsule));
        _statusBarIsland = BuildStatusBarChoice("status-bar-island", UiStrings.PageDesktopStatusIslandTitle, UiStrings.PageDesktopStatusIslandSubtitle, StatusBarMonitorDemo(StatusBarMode.Island));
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
        page.Children.Add(SectionTitle(UiStrings.PageDesktopPlacement));
        page.Children.Add(Hint(UiStrings.PageDesktopPlacementNote));
        page.Children.Add(BuildDesktopPlacementTable());

        // —— 窗口与看板（SET-UX-ROW-3：按状态条选档联动显隐——摆的项都是当前形态真有作用的）——
        page.Children.Add(SectionTitle(UiStrings.PageDesktopWindowsTitle));
        // 岛=五项全显；胶囊=岛家族三项（布局/数值/贴边）无桌面悬浮组件可作用，隐藏；
        // 关闭=只留看板开关（无任何悬浮面，连不透明度都无从作用）。切档重建本页（SaveStatusBarMode
        // 延后一拍）即得新集合，本方法只做纯条件渲染（SET-UX-01 页面构造零写入）。
        var island = mode == StatusBarMode.Island;
        if (island)
        {
            // ① 桌面组件布局（PinDisplayMode 原字段：panel=集中在一个窗口 / floating=支持的组件独立显示）。
            // 悬浮形态档自组件中心收编至此正名：它是桌面布局档，不是载体开关；重启生效（ApplySettingsEffects 不重建宿主形态）。
            _desktopLayoutBox = new ComboBox { Header = UiStrings.PageDesktopLayoutHeader, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_desktopLayoutBox, "desktop-layout-box"); // UIA 取证：布局档驱动
            foreach (var item in new[] { ("panel", UiStrings.PageDesktopLayoutPanel), ("floating", UiStrings.PageDesktopLayoutFloating) })
            {
                var layoutItem = new ComboBoxItem { Content = item.Item2, Tag = item.Item1 };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(layoutItem, $"layout-{item.Item1}");
                _desktopLayoutBox.Items.Add(layoutItem);
            }
            _desktopLayoutBox.SelectedIndex = IndexOfTag(_desktopLayoutBox, _runtime.Config.App.PinDisplayMode);
            _desktopLayoutBox.SelectionChanged += (_, _) => SavePinDisplayMode();
            page.Children.Add(_desktopLayoutBox);
            page.Children.Add(Hint(UiStrings.PageDesktopLayoutHint));

            // ② 在桌面显示数值和额度（NumericFloatingEnabled 原字段正名）：同时闸集中面板与独立窗的数值类组件
            //     （WidgetDisplayPolicy.IsNumericSuppressed 两宿主同口径）。
            _numericFloatingToggle = new ToggleSwitch { Header = UiStrings.PageDesktopNumericHeader, IsOn = _runtime.Config.App.NumericFloatingEnabled };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_numericFloatingToggle, "numeric-floating-toggle"); // UIA 取证：数值总开关驱动
            _numericFloatingToggle.Toggled += (_, _) => SaveNumericFloating();
            page.Children.Add(_numericFloatingToggle);
            page.Children.Add(Hint(UiStrings.PageDesktopNumericHint));
        }
        else
        {
            // 未建的控件显式置 null——重建后不留旧页实例（保存链只从活控件来，但宁可不留可能触到的旧引用）
            _desktopLayoutBox = null!;
            _numericFloatingToggle = null!;
        }

        // ③ 允许打开看板（BoardEnabled 原字段收编至此）：关=热键/托盘/岛点击不可唤起且已开即收。
        // 提示当前热键与可用入口（热键改动后本页重建时刷新——SelectModule 每次重建右栏）。
        // 三档都在（看板是独立窗，与状态条形态无关）。
        _boardToggle = new ToggleSwitch { Header = UiStrings.PageDesktopBoardHeader, IsOn = _runtime.Config.App.BoardEnabled };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_boardToggle, "board-toggle"); // UIA 取证：看板开关驱动
        _boardToggle.Toggled += (_, _) => SaveBoardEnabled();
        page.Children.Add(_boardToggle);
        var boardHotkey = string.IsNullOrWhiteSpace(_runtime.Config.App.Hotkey) ? "Ctrl+Alt+B" : _runtime.Config.App.Hotkey;
        page.Children.Add(Hint(UiStrings.PageDesktopBoardHint(boardHotkey)));

        // ④ 窗口不透明度（UiOpacity 原字段移入本页）：百分比读数实时随滑杆，改动即时生效。
        // 作用于悬浮面与胶囊（App 侧四宿主同值），关闭档已无任何悬浮面 → 该档不摆。
        if (mode != StatusBarMode.Off)
        {
            _desktopOpacityValue = new TextBlock
            {
                Text = $"{(int)Math.Round(Math.Clamp(_runtime.Config.App.UiOpacity, 0.2, 1.0) * 100)}%",
                FontSize = DesignTokens.FontBody,
                Foreground = new SolidColorBrush(ThemeColors.Label()),
                VerticalAlignment = VerticalAlignment.Center,
            };
            _desktopOpacitySlider = new Slider
            {
                Header = UiStrings.PageDesktopOpacityHeader,
                Minimum = 0.2, // 与运行时 clamp(0.2,1.0) 同口径（UI/UX 审计：上下限不一致滑杆一碰就跳）
                Maximum = 1.0,
                StepFrequency = 0.05,
                Value = Math.Clamp(_runtime.Config.App.UiOpacity, 0.2, 1.0),
                Width = 240,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_desktopOpacitySlider, "desktop-opacity-slider"); // UIA 取证：不透明度驱动
            _desktopOpacitySlider.ValueChanged += (_, _) => SaveDesktopOpacity();
            var opacityRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            opacityRow.Children.Add(_desktopOpacitySlider);
            opacityRow.Children.Add(_desktopOpacityValue);
            page.Children.Add(opacityRow);
        }
        else
        {
            _desktopOpacitySlider = null!;
            _desktopOpacityValue = null!;
        }

        // ⑤ 面板贴边时收起（EdgeCollapseEnabled 原字段移入本页；AutomationId 沿用 W4 场景锚点）。
        // 注明只作用于集中面板（独立悬浮窗无贴边收起语义）。
        if (island)
        {
            _edgeCollapseToggle = new ToggleSwitch { Header = UiStrings.SettingsEdgeCollapse, IsOn = _runtime.Config.App.EdgeCollapseEnabled };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_edgeCollapseToggle, "edge-collapse-toggle"); // UIA 取证：开关驱动（场景 W4 锚点不变）
            _edgeCollapseToggle.Toggled += (_, _) => SaveEdgeCollapse();
            page.Children.Add(_edgeCollapseToggle);
            page.Children.Add(Hint(UiStrings.PageDesktopEdgeHint));
            // V2-DESKTOP-1：岛档下五项全显——底部给确认反馈（原型「当前为悬浮岛形态，以上选项全部可用」）
            page.Children.Add(new TextBlock
            {
                Text = UiStrings.PageDesktopIslandAllAvailable,
                FontSize = DesignTokens.FontFootnote + 1,
                Foreground = new SolidColorBrush(ThemeColors.StatusOk()),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0),
            });
        }
        else
        {
            _edgeCollapseToggle = null!;
            // 隐藏原因直显（不静默消失）：切回顶部悬浮岛即恢复
            page.Children.Add(Hint(mode == StatusBarMode.Capsule
                ? UiStrings.PageDesktopHiddenCapsule
                : UiStrings.PageDesktopHiddenOff));
        }

        return page;
    }

    /// <summary>V2-DESKTOP-1「组件放在哪里」表：真实组件清单，桌面/悬浮岛两列由 ComponentPlacement
    /// 单源判定（与组件中心行同口径），第三列直达组件样式/数据来源；不重复勾选入口（显隐在组件中心）。</summary>
    private UIElement BuildDesktopPlacementTable()
    {
        var app = _runtime.Config.App;
        var islandOn = StatusBarMode.Read(app) == StatusBarMode.Island;
        var groups = ComponentCenterCatalog.Group(_runtime.Config.Widgets);
        var items = groups.Where(g => g.Key != ComponentCenterCatalog.CategoryIsland)
            .SelectMany(g => g.Items)
            .Where(item => _runtime.Config.Widgets.Any(w => w.Id == item.WidgetId)) // 虚拟环/条不占桌面
            .ToList();
        if (items.Count == 0)
        {
            return new Border
            {
                Padding = new Thickness(12, 8, 12, 8),
                CornerRadius = DesignTokens.RadiusCard,
                Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
                Child = Hint(UiStrings.PageDesktopPlacementEmpty),
            };
        }

        var card = new Border
        {
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
        };
        var list = new StackPanel { Spacing = 6 };
        foreach (var item in items)
        {
            var widget = _runtime.Config.Widgets.First(w => w.Id == item.WidgetId);
            var descriptor = AllWidgetDescriptors().FirstOrDefault(d => d.Type == widget.Type);
            var connection = _runtime.Config.Connections.FirstOrDefault(c => c.Id == widget.ConnectionId);
            var desktop = ComponentPlacement.DescribeDesktop(widget, descriptor, app,
                connectionEnabled: connection?.Enabled ?? true,
                numericFloatingEnabled: app.NumericFloatingEnabled,
                floatingMode: string.Equals(app.PinDisplayMode, "floating", StringComparison.OrdinalIgnoreCase));
            var islandRank = app.IslandComponents.IndexOf(item.WidgetId) + 1;
            var island = ComponentPlacement.DescribeIsland(app, item.WidgetId, islandOn, islandRank);

            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(2, 4, 2, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            label.Children.Add(new TextBlock
            {
                Text = item.Label,
                FontSize = DesignTokens.FontBody,
                Foreground = new SolidColorBrush(ThemeColors.Label()),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            label.Children.Add(new TextBlock
            {
                Text = connection is null ? UiStrings.PageDesktopPlacementSourceMissing : connection.Id,
                FontSize = DesignTokens.FontFootnote,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            Grid.SetColumn(label, 0);
            row.Children.Add(label);
            // 桌面列：ComponentPlacement 状态（真数据，与组件中心行同口径）
            var desktopChip = new TextBlock
            {
                Text = ComponentPlacement.DesktopLabel(desktop.State),
                FontSize = DesignTokens.FontFootnote + 1,
                Foreground = new SolidColorBrush(desktop.Shown ? ThemeColors.StatusOk() : ThemeColors.TextSecondary()),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(desktopChip, 1);
            row.Children.Add(desktopChip);
            // 岛列：已上岛=状态 chip，未上岛=加入悬浮岛链接（白名单尾插，落库后刷新）
            FrameworkElement islandCell;
            if (island.Shown)
            {
                islandCell = new TextBlock
                {
                    Text = ComponentPlacement.IslandLabel(island.State),
                    FontSize = DesignTokens.FontFootnote + 1,
                    Foreground = new SolidColorBrush(ThemeColors.StatusOk()),
                    VerticalAlignment = VerticalAlignment.Center,
                };
            }
            else
            {
                var add = new HyperlinkButton { Content = UiStrings.PageDesktopPlacementAddIsland, FontSize = DesignTokens.FontFootnote + 1 };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(add, $"desktop-add-island-{item.WidgetId}");
                var capturedId = item.WidgetId;
                add.Click += (_, _) => AddWidgetToIsland(capturedId);
                islandCell = add;
            }
            Grid.SetColumn(islandCell, 2);
            row.Children.Add(islandCell);
            // 操作列：组件样式 / 数据来源（来源未连接直达数据来源）
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            var styleLink = new HyperlinkButton { Content = UiStrings.PageDesktopPlacementEditStyle, FontSize = DesignTokens.FontFootnote + 1 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(styleLink, $"desktop-edit-style-{item.WidgetId}");
            var captured = item.WidgetId;
            styleLink.Click += (_, _) => OpenWidgetStyle(captured);
            actions.Children.Add(styleLink);
            if (connection is null || !connection.Enabled)
            {
                var sourceLink = new HyperlinkButton { Content = UiStrings.PageDesktopPlacementOpenSource, FontSize = DesignTokens.FontFootnote + 1 };
                sourceLink.Click += (_, _) => OpenSourcesService(connection?.Type ?? "http");
                actions.Children.Add(sourceLink);
            }
            Grid.SetColumn(actions, 3);
            row.Children.Add(actions);
            list.Children.Add(row);
        }
        card.Child = list;
        return card;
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
        _rightHost.Content = BuildDesktopPage();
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
    private Microsoft.UI.Xaml.Controls.RadioButton BuildStatusBarChoice(string automationId, string title, string subtitle, UIElement demo)
    {
        var titleLabel = new TextBlock
        {
            Text = title,
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(ThemeColors.Label()),
        };
        var subtitleLabel = new TextBlock
        {
            Text = subtitle,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        };
        var textColumn = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        textColumn.Children.Add(titleLabel);
        textColumn.Children.Add(subtitleLabel);

        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        content.Children.Add(demo);
        content.Children.Add(textColumn);

        var radio = new Microsoft.UI.Xaml.Controls.RadioButton
        {
            Content = content,
            Padding = new Thickness(6, 4, 6, 4),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(radio, automationId); // UIA 取证：状态条三档驱动
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(radio, title); // 读屏可辨（原型 aria-label 面）
        return radio;
    }

    /// <summary>位置示意：显示器小框（64×44），off=空框、capsule=右下角胶囊点、island=顶部居中岛块
    /// （原型 .monitor/.capsule/.island 等价物——用户不看文字也能认出位置）。</summary>
    private UIElement StatusBarMonitorDemo(string mode)
    {
        var monitor = new Grid { Width = 64, Height = 44 };
        var frame = new Border
        {
            Background = new SolidColorBrush(SeverityPalette.Rgb(255, 24, 28, 36)),
            BorderBrush = new SolidColorBrush(ThemeColors.TextSecondary()),
            BorderThickness = new Thickness(1),
            CornerRadius = DesignTokens.RadiusControl,
        };
        monitor.Children.Add(frame);
        if (mode == StatusBarMode.Capsule)
        {
            // 右下角：小胶囊点（右下 margin 贴角）
            monitor.Children.Add(new Border
            {
                Width = 22,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(SeverityPalette.Rgb(255, 96, 165, 250)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 4, 4),
            });
        }
        else if (mode == StatusBarMode.Island)
        {
            // 顶部居中：岛块（Dynamic Island 位）
            monitor.Children.Add(new Border
            {
                Width = 26,
                Height = 9,
                CornerRadius = new CornerRadius(4.5),
                Background = new SolidColorBrush(SeverityPalette.Rgb(255, 5, 8, 12)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 0, 0),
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
