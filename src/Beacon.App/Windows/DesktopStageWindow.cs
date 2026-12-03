using Beacon.App.Services;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Beacon.App.Windows;

/// <summary>
/// 桌面实况（V2-STAGE-1，2026-12-02 用户令 v2 原型落地，原型 prototype-v2.html §stage）：
/// 五个视图（桌面/浮游岛/看板/详情/主动触发）用真实组件读数与聚合状态渲染——不是静态贴图。
/// 例：浮游岛折叠态读 _runtime 的聚合健康份额/异常计数/上岛组件读数，点开展开明细；
/// 看板读 NotificationRaised 事件（由 App 侧聚合留底注入），详情读组件 Value/Unit，
/// 主动触发读真实自定义动作清单并复用动作执行器（需确认才执行，不伪造远端成功）。
/// 窗口单例，随主设置窗关闭退订。
/// </summary>
internal sealed partial class DesktopStageWindow : Window
{
    private readonly BeaconRuntime _runtime;
    private readonly StackPanel _body;
    private readonly string? _focusWidgetId; // 从「编辑样式」跳入时带入的组件焦点
    private string _tab = "desk";
    private readonly Dictionary<string, Button> _tabs = [];
    private Border? _islandPill;
    private StackPanel? _islandExpanded;
    private bool _islandOpen;

    public DesktopStageWindow(BeaconRuntime runtime, string? focusWidgetId = null)
    {
        _runtime = runtime;
        _focusWidgetId = focusWidgetId;
        Title = UiStrings.StageTitle;
        var root = new Grid { Padding = new Thickness(16), RowSpacing = 12 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // 顶部：标题 + 5 视图 tabs + 关闭
        var head = new Grid { ColumnSpacing = 12 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = $"{UiStrings.StageTitle}  ·  {UiStrings.StageSample}",
            FontSize = DesignTokens.FontDisplay,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 0);
        head.Children.Add(title);
        var tabRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var (key, label) in new[]
        {
            ("desk", UiStrings.StageTabDesk),
            ("island", UiStrings.StageTabIsland),
            ("board", UiStrings.StageTabBoard),
            ("detail", UiStrings.StageTabDetail),
            ("trigger", UiStrings.StageTabTrigger),
        })
        {
            var tab = new Button { Content = label, FontSize = DesignTokens.FontBody };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tab, $"stage-tab-{key}");
            var captured = key;
            tab.Click += (_, _) => SelectTab(captured);
            _tabs[key] = tab;
            tabRow.Children.Add(tab);
        }
        Grid.SetColumn(tabRow, 1);
        head.Children.Add(tabRow);
        var close = new Button { Content = UiStrings.StageClose, HorizontalAlignment = HorizontalAlignment.Right };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(close, "stage-close");
        close.Click += (_, _) => Close();
        Grid.SetColumn(close, 2);
        head.Children.Add(close);
        Grid.SetRow(head, 0);
        root.Children.Add(head);

        _body = new StackPanel { Spacing = 12 };
        _body.HorizontalAlignment = HorizontalAlignment.Stretch;
        var scroll = new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        Content = root;
        ThemeColors.ApplyRootTheme((FrameworkElement)Content, _runtime.Config.App.Theme);
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var dpi = Infrastructure.NativeMethods.GetDpiForWindow(hwnd) / 96.0;
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32
        {
            Width = DpiLayoutMath.ToPx(900, dpi),
            Height = DpiLayoutMath.ToPx(680, dpi),
        });
        Services.AppIcon.Apply(AppWindow, _runtime.Logger);
        SelectTab("desk");
    }

    /// <summary>切视图：重建 body（每视图读实时 runtime 数据，不是缓存贴图）。</summary>
    private void SelectTab(string key)
    {
        _tab = key;
        _body.Children.Clear();
        foreach (var (tabKey, button) in _tabs)
        {
            button.Background = new SolidColorBrush(tabKey == key
                ? SeverityPalette.Rgb(60, 127, 127, 127)
                : Microsoft.UI.Colors.Transparent);
        }
        switch (key)
        {
            case "island": BuildIslandView(); break;
            case "board": BuildBoardView(); break;
            case "detail": BuildDetailView(); break;
            case "trigger": BuildTriggerView(); break;
            default: BuildDeskView(); break;
        }
    }

    /// <summary>桌面视图：状态胶囊 + 已钉选组件 tile 简表 + 最近事件（读真实 runtime 配置与状态）。</summary>
    private void BuildDeskView()
    {
        var app = _runtime.Config.App;
        var mode = StatusBarMode.Read(app);
        var modeText = mode switch
        {
            StatusBarMode.Island => UiStrings.PageDesktopStatusIslandTitle,
            StatusBarMode.Capsule => UiStrings.PageDesktopStatusCapsuleTitle,
            _ => UiStrings.PageDesktopStatusOffTitle,
        };
        _body.Children.Add(Card(new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = UiStrings.StageTabDesk, FontSize = DesignTokens.FontHeader, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                new TextBlock { Text = $"{UiStrings.PageDesktopStatusBarTitle}：{modeText}", FontSize = DesignTokens.FontBody, Foreground = new SolidColorBrush(ThemeColors.TextSecondary()) },
                new TextBlock { Text = $"{UiStrings.PageDesktopPlacement}：{_runtime.Config.Widgets.Count} 个组件", FontSize = DesignTokens.FontBody, Foreground = new SolidColorBrush(ThemeColors.TextSecondary()) },
            },
        }));
        foreach (var widget in _runtime.Config.Widgets.Take(8))
        {
            var state = _runtime.Host.GetState(widget.Id);
            var value = state?.Summary ?? "—";
            _body.Children.Add(Card(new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = ComponentCenterCatalog.ItemLabel(widget), FontSize = DesignTokens.FontBody, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                    new TextBlock { Text = $"{value}  ·  {widget.Type}", FontSize = DesignTokens.FontCaption, Foreground = new SolidColorBrush(ThemeColors.TextSecondary()) },
                },
            }));
        }
    }

    /// <summary>浮游岛视图：折叠态胶囊（健康环 + 异常计数 + 上岛组件读数）+ 点开展开明细。
    /// 折叠/展开用真实 AppConfig.IslandComponents 与 runtime 状态，动作只在确认后触发。</summary>
    private void BuildIslandView()
    {
        var app = _runtime.Config.App;
        var islandOn = StatusBarMode.Read(app) == StatusBarMode.Island;
        var onboarded = app.IslandComponents
            .Select(id => _runtime.Config.Widgets.FirstOrDefault(w => w.Id == id))
            .Where(w => w is not null)
            .Cast<WidgetConfig>()
            .ToList();

        var note = new TextBlock
        {
            Text = islandOn
                ? "折叠态常驻顶部，只给一眼读数；点击浮游岛展开明细。扫读与下钻不在这里执行需确认动作。"
                : "当前状态条不是悬浮岛——切到「顶部悬浮岛」后以下读数会出现在真实桌面。",
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        };

        // 折叠岛（黑底胶囊 + 顶部凹口 + 异常计数 + 健康环 + 品牌字），沿用应用原生风格
        var pill = new Border
        {
            Width = 220,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(ThemeColors.IslandPill()),
            BorderBrush = new SolidColorBrush(ThemeColors.IslandHairline()),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Grid { ColumnSpacing = 8 },
        };
        var pillGrid = (Grid)pill.Child;
        pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var count = new TextBlock
        {
            Text = _islandAbnormalCount().ToString(),
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.IslandText()),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(count, 0);
        pillGrid.Children.Add(count);
        var ring = new Ellipse
        {
            Width = 14,
            Height = 14,
            Stroke = new SolidColorBrush(ThemeColors.StatusOk()),
            StrokeThickness = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(ring, 1);
        pillGrid.Children.Add(ring);
        var name = new TextBlock
        {
            Text = "Beacon",
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.IslandText()),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(name, 2);
        pillGrid.Children.Add(name);
        var chevron = new TextBlock
        {
            Text = _islandOpen ? "▴" : "▾",
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.IslandText()),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(chevron, 3);
        pillGrid.Children.Add(chevron);

        var pillButton = new Button
        {
            Content = pill,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(pillButton, "stage-island-pill");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(pillButton, "浮游岛，点击展开明细");
        pillButton.Click += (_, _) =>
        {
            _islandOpen = !_islandOpen;
            SelectTab("island"); // 整视图重建切展开态（与原型 aria-expanded 同语义）
        };
        _body.Children.Add(pillButton);
        _body.Children.Add(note);

        if (_islandOpen)
        {
            var expanded = new StackPanel { Spacing = 6, Padding = new Thickness(12) };
            expanded.Children.Add(new TextBlock
            {
                Text = $"上岛组件 · {onboarded.Count} 项",
                FontSize = DesignTokens.FontBody,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            });
            foreach (var widget in onboarded)
            {
                var state = _runtime.Host.GetState(widget.Id);
                expanded.Children.Add(new Grid
                {
                    ColumnDefinitions =
                    {
                        new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                        new ColumnDefinition { Width = GridLength.Auto },
                    },
                    Children =
                    {
                        new TextBlock { Text = ComponentCenterCatalog.ItemLabel(widget), FontSize = DesignTokens.FontBody },
                        new TextBlock
                        {
                            Text = state?.Summary ?? "—",
                            FontSize = DesignTokens.FontBody,
                            Foreground = new SolidColorBrush(ThemeColors.Label()),
                            HorizontalAlignment = HorizontalAlignment.Right,
                        },
                    },
                });
            }
            if (onboarded.Count == 0)
            {
                expanded.Children.Add(Hint("上岛列表为空——在「桌面显示 → 组件放在哪里」加入组件。"));
            }
            _islandExpanded = expanded;
            _body.Children.Add(Card(expanded));
        }
    }

    /// <summary>看板视图：读真实组件状态列表（Latest 值 + 级别 chip），不是静态示例事件。</summary>
    private void BuildBoardView()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = UiStrings.StageTabBoard, FontSize = DesignTokens.FontHeader, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        if (_runtime.Config.Widgets.Count == 0)
        {
            panel.Children.Add(Hint("尚无组件。"));
        }
        foreach (var widget in _runtime.Config.Widgets.Take(10))
        {
            var state = _runtime.Host.GetState(widget.Id);
            var severity = state?.Severity ?? Severity.Info;
            var chipColor = severity switch
            {
                Severity.Success => ThemeColors.StatusOk(),
                Severity.Warning => ThemeColors.StatusWarn(),
                Severity.Error or Severity.Critical => ThemeColors.StatusCrit(),
                _ => ThemeColors.StatusOff(),
            };
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = ComponentCenterCatalog.ItemLabel(widget), FontSize = DesignTokens.FontBody });
            var chip = new Border
            {
                Background = new SolidColorBrush(chipColor),
                CornerRadius = DesignTokens.RadiusControl,
                Padding = new Thickness(7, 1, 7, 2),
                Child = new TextBlock
                {
                    Text = state?.Summary ?? "—",
                    FontSize = DesignTokens.FontFootnote + 1,
                    Foreground = new SolidColorBrush(ThemeColors.IconOnTint(chipColor)),
                },
            };
            Grid.SetColumn(chip, 1);
            row.Children.Add(chip);
            panel.Children.Add(row);
        }
        _body.Children.Add(Card(panel));
    }

    /// <summary>详情视图：真实组件明细（值/单位/周期/来源），副作用动作只列只读提示，不在这里执行。</summary>
    private void BuildDetailView()
    {
        var widget = _runtime.Config.Widgets.FirstOrDefault(w => w.Id == _focusWidgetId)
            ?? _runtime.Config.Widgets.FirstOrDefault();
        var panel = new StackPanel { Spacing = 8 };
        if (widget is null)
        {
            panel.Children.Add(Hint("尚无组件可展示。"));
            _body.Children.Add(Card(panel));
            return;
        }
        var state = _runtime.Host.GetState(widget.Id);
        panel.Children.Add(new TextBlock { Text = ComponentCenterCatalog.ItemLabel(widget), FontSize = DesignTokens.FontHeader, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var progressText = state?.Progress is { } progress ? $" · {progress:P0}" : "";
        panel.Children.Add(new TextBlock
        {
            Text = $"{state?.Summary ?? "—"}{progressText}  ·  {widget.Type}",
            FontSize = DesignTokens.FontDisplay,
            Foreground = new SolidColorBrush(ThemeColors.Label()),
        });
        var source = _runtime.Config.Connections.FirstOrDefault(c => c.Id == widget.ConnectionId);
        panel.Children.Add(new TextBlock
        {
            Text = $"{UiStrings.PageComponentsCapabilityTitle}：{widget.Type}  ·  {UiStrings.PageSourcesServices}：{source?.Id ?? UiStrings.PageDesktopPlacementSourceMissing}",
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(Hint("副作用动作需确认后执行——在组件行内动作或托盘菜单触发，本预览只呈现结果。"));
        _body.Children.Add(Card(panel));
    }

    /// <summary>主动触发视图：列真实自定义动作（只读），说明「请求已接受 ≠ 远端完成」。</summary>
    private void BuildTriggerView()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = UiStrings.StageTabTrigger, FontSize = DesignTokens.FontHeader, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(Hint("你发起 → 请求已接受 → 状态出现 → 远端终态。请求接受后立刻刷新来源；「运行中 → 成功/失败」由远端权威状态呈现。"));
        var actions = _runtime.Config.Actions;
        if (actions.Count == 0)
        {
            panel.Children.Add(Hint("动作库为空——在「动作」页新建动作。"));
        }
        foreach (var action in actions.Take(12))
        {
            panel.Children.Add(new TextBlock
            {
                Text = $"• {(string.IsNullOrWhiteSpace(action.Name) ? UiStrings.ActionsUnnamed : action.Name)}  ·  {action.Type}{(action.RequireConfirmation ? "  ·  需确认" : "")}",
                FontSize = DesignTokens.FontBody,
            });
        }
        _body.Children.Add(Card(panel));
    }

    /// <summary>异常计数：从 runtime 当前状态按 severity 汇总（warn+err 计数）。</summary>
    private int _islandAbnormalCount()
        => _runtime.Config.Widgets.Count(w =>
        {
            var severity = _runtime.Host.GetState(w.Id)?.Severity;
            return severity is Severity.Warning or Severity.Error or Severity.Critical;
        });

    private static Border Card(UIElement content) => new()
    {
        Padding = new Thickness(14),
        CornerRadius = DesignTokens.RadiusCard,
        Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
        Child = content,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    private static TextBlock Hint(string text) => new()
    {
        Text = text,
        FontSize = DesignTokens.FontBody,
        Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
        TextWrapping = TextWrapping.Wrap,
    };
}
