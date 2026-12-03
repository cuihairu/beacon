using Beacon.App.Services;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Beacon.App.Windows;

internal sealed partial class SettingsWindow
{
    // —— V2-STYLE-1/3：组件样式页（2026-12-02 用户令 v2 原型落地，原型 prototype-v2.html §style）——
    // 样式选择卡 + 实时预览 + 恢复默认 + 高级 JSON 折叠 + 四位置独立样式。落库走 ProgressStyles.ResolveFor
    // 的键约定：config["progressStyle.{surface}"]（surface=desktop/island/board/detail）→ 组件级
    // config["progressStyle"] → 全局 Appearance.ProgressStyle；三档为运行时真实支持的样式，不放假选项。

    private readonly System.Collections.Generic.Dictionary<string, Button> _styleCardButtons = [];
    private TextBlock? _styleFeedback;
    private ComboBox? _styleQualityBox;
    private Border? _stylePreviewHost;
    private string _styleSurface = ProgressStyles.SurfaceDesktop; // V2-STYLE-3：当前编辑位置（原型 tabs）
    private string _stylePending = ProgressStyles.Bar; // 待应用的样式档（原型「选择后点应用」）
    private string? _stylePendingKey; // 位置/组件焦点变化时重新从配置同步待应用档
    private int _styleQuality; // 数据状态预览档，重建页面时保留
    private string? _styleFeedbackText;
    private bool _styleFeedbackError;
    private static string SurfaceLabel(string surface) => surface switch
    {
        ProgressStyles.SurfaceIsland => UiStrings.PageStyleSurfaceIsland,
        ProgressStyles.SurfaceBoard => UiStrings.PageStyleSurfaceBoard,
        ProgressStyles.SurfaceDetail => UiStrings.PageStyleSurfaceDetail,
        _ => UiStrings.PageStyleSurfaceDesktop,
    };

    /// <summary>位置短名（原型 tabs/Apply/预览标题）：四位置对照卡沿用 SurfaceLabel 长名。</summary>
    private static string SurfaceShortLabel(string surface) => surface switch
    {
        ProgressStyles.SurfaceIsland => UiStrings.PageStyleSurfaceIslandShort,
        ProgressStyles.SurfaceBoard => UiStrings.PageStyleSurfaceBoardShort,
        ProgressStyles.SurfaceDetail => UiStrings.PageStyleSurfaceDetailShort,
        _ => UiStrings.PageStyleSurfaceDesktopShort,
    };

    private static string StyleLabel(string tag)
        => StyleChoices().FirstOrDefault(c => c.Tag == tag).Label ?? tag;

    /// <summary>V2-STYLE-3：当前组件与位置解析出的样式档（未见覆盖=继承组件/全局档）。</summary>
    private string CurrentSurfaceStyle()
        => ProgressStyles.ResolveFor(
            _runtime.Config.FindWidget(_focusWidgetId ?? "")?.Config,
            _styleSurface,
            _runtime.Config.App.Appearance.ProgressStyle);

    /// <summary>样式档定义（Tag 与运行时 MotionEngine.ProgressStyle 同词汇）。</summary>
    private static (string Tag, string Label, string Desc)[] StyleChoices() =>
    [
        ("bar", UiStrings.PageProgressBar, UiStrings.PageStyleBarDesc),
        ("ring", UiStrings.PageStyleRing, UiStrings.PageStyleRingDesc),
        ("number", UiStrings.PageStyleNumber, UiStrings.PageStyleNumberDesc),
        ("pool", UiStrings.PageProgressPool, UiStrings.PageStylePoolDesc),
        ("aquarium", UiStrings.PageProgressAquarium, UiStrings.PageStyleAquariumDesc),
    ];

    /// <summary>组件样式页：样式选择卡网格 + 预览 + 底部动作 + 高级 JSON 折叠。</summary>
    private UIElement BuildStylePage()
    {
        var page = PageShell();

        var stageButton = new Button { Content = UiStrings.PageStyleOpenStage };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(stageButton, "style-open-stage");
        stageButton.Click += (_, _) => OpenDesktopStage();
        page.Children.Add(V2PageHead(UiStrings.PageStyleTitle, UiStrings.PageStyleSubtitle, stageButton));

        // 位置 tabs：桌面 / 悬浮岛 / 看板状态行 / 详情（原型 .tabs）
        var tabs = new Grid { ColumnSpacing = 4, Margin = new Thickness(0, 0, 0, 4) };
        for (var i = 0; i < ProgressStyles.Surfaces.Length; i++)
        {
            tabs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        for (var i = 0; i < ProgressStyles.Surfaces.Length; i++)
        {
            var surface = ProgressStyles.Surfaces[i];
            var selected = surface == _styleSurface;
            var tab = new Button
            {
                Content = SurfaceShortLabel(surface),
                Background = SelectedCardBackground(selected),
                BorderBrush = new SolidColorBrush(selected ? ThemeColors.Brand() : ThemeColors.TextTertiary()),
                BorderThickness = new Thickness(0, 0, 0, selected ? 2 : 0),
                CornerRadius = new CornerRadius(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tab, $"style-surface-{surface}");
            var captured = surface;
            tab.Click += (_, _) =>
            {
                _styleSurface = captured;
                // 位置变化 → pendingKey 变化 → BuildStylePage 会从该位置真实配置重新同步待应用档。
                _rightHost.Content = BuildStylePage();
            };
            Grid.SetColumn(tab, i);
            tabs.Children.Add(tab);
        }
        page.Children.Add(tabs);

        // 显示样式 + 预览并排（原型 .style-layout）
        // 只在切换位置/组件焦点时同步待应用档；点卡片只改_pending，绝不能在这里覆盖。
        var pendingKey = $"{_styleSurface}|{_focusWidgetId}";
        if (_stylePendingKey != pendingKey)
        {
            _stylePending = CurrentSurfaceStyle();
            _stylePendingKey = pendingKey;
        }
        var chosen = _stylePending;
        var layout = new Grid { ColumnSpacing = 16 };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340, GridUnitType.Pixel), MinWidth = 0 });

        var left = new StackPanel { Spacing = 8 };
        left.Children.Add(V2SectionHead(UiStrings.PageStyleStylesTitle, CurrentStyleInheritNote()));
        _styleCardButtons.Clear();
        var choices = StyleChoices();
        var styleGrid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        for (var i = 0; i < 2; i++)
        {
            styleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        for (var i = 0; i < 3; i++)
        {
            styleGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        for (var index = 0; index < choices.Length; index++)
        {
            var (tag, label, desc) = choices[index];
            var card = BuildStyleCard(tag, label, desc, tag == chosen);
            Grid.SetRow(card, index / 2);
            Grid.SetColumn(card, index % 2);
            styleGrid.Children.Add(card);
        }
        left.Children.Add(styleGrid);
        Grid.SetColumn(left, 0);
        layout.Children.Add(left);

        var right = new StackPanel { Spacing = 8 };
        _styleQualityBox = new ComboBox { MinWidth = 150, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (tag, label) in new[]
        {
            ("0", UiStrings.PageStyleQualityValid),
            ("1", UiStrings.PageStyleQualityEmpty),
            ("2", UiStrings.PageStyleQualityOffline),
            ("3", UiStrings.PageStyleQualityStale),
        })
        {
            _styleQualityBox.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
        }
        _styleQualityBox.SelectedIndex = _styleQuality;
        _styleQualityBox.SelectionChanged += (_, _) =>
        {
            _styleQuality = _styleQualityBox.SelectedIndex;
            // 只换预览卡内容，不重建整页（否则选择框和焦点都会被打回）。
            if (_stylePreviewHost is { } host)
            {
                host.Child = BuildStylePreview(_stylePending, _styleQuality).Child;
            }
        };
        right.Children.Add(V2Between(
            new TextBlock { Text = UiStrings.PageStylePreview(SurfaceShortLabel(_styleSurface)), FontSize = DesignTokens.FontSubtitle, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
            _styleQualityBox));
        _stylePreviewHost = BuildStylePreview(chosen, _styleQuality);
        right.Children.Add(_stylePreviewHost);
        Grid.SetColumn(right, 1);
        layout.Children.Add(right);
        page.Children.Add(layout);

        // 底部动作（原型 .foot-actions）
        _styleFeedback = new TextBlock
        {
            Text = UiStrings.PageStyleApplyHint,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_styleFeedback, "style-feedback");
        if (_styleFeedbackText is { } saved)
        {
            Feedback(_styleFeedback, saved, _styleFeedbackError);
        }
        var reset = new Button { Content = UiStrings.PageStyleReset };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(reset, "style-reset");
        reset.Click += (_, _) => ResetSurfaceStyle();
        var apply = new Button
        {
            Content = UiStrings.PageStyleApply(SurfaceShortLabel(_styleSurface)),
            Background = new SolidColorBrush(ThemeColors.Brand()),
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(apply, "style-apply");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(apply, "button.style.apply"); // P0-2：语义键，文案随语言/位置变
        apply.Click += (_, _) => ApplySurfaceStyleChoice(_stylePending);
        var foot = new Grid { ColumnSpacing = 10 };
        foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_styleFeedback, 0);
        foot.Children.Add(_styleFeedback);
        var footButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        footButtons.Children.Add(reset);
        footButtons.Children.Add(apply);
        Grid.SetColumn(footButtons, 1);
        foot.Children.Add(footButtons);
        page.Children.Add(foot);

        // 高级：组件树 JSON 编辑器（折叠收起，不抢原型主视线）
        page.Children.Add(new Expander
        {
            Header = UiStrings.ProviderTreeExpander,
            Content = BuildComponentTreeEditor(),
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });

        page.Children.Add(V2SectionHead(UiStrings.PageStyleSurfaces, UiStrings.PageStyleSurfacesNote));
        page.Children.Add(BuildSurfacesGrid());
        page.Children.Add(V2SectionHead(UiStrings.PageStyleGallery, UiStrings.PageStyleGalleryNote));
        page.Children.Add(BuildStyleGallery());
        page.Children.Add(V2SectionHead(UiStrings.PageStyleOtherData, UiStrings.PageStyleOtherDataNote));
        page.Children.Add(BuildOtherDataCards());
        return page;
    }

    /// <summary>四位置同屏对照：同一组件在桌面/悬浮岛/看板/详情四种呈现（真状态读数，不造假数据）。</summary>
    private UIElement BuildSurfacesGrid()
    {
        var widget = _runtime.Config.Widgets.FirstOrDefault(w => w.Id == _focusWidgetId)
            ?? _runtime.Config.Widgets.FirstOrDefault();
        var state = widget is null ? null : _runtime.Host.GetState(widget.Id);
        var label = widget is null ? "—" : ComponentCenterCatalog.ItemLabel(widget);
        var value = state?.Summary ?? "—";
        var desktopStyle = ProgressStyles.ResolveFor(widget?.Config, ProgressStyles.SurfaceDesktop, _runtime.Config.App.Appearance.ProgressStyle);
        var grid = new Grid { ColumnSpacing = 12 };
        for (var i = 0; i < 4; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        (string Title, string HintText, UIElement Body, string Foot)[] surfaces =
        [
            (UiStrings.PageStyleSurfaceDesktop, UiStrings.PageStyleSurfaceDesktopHint,
                new StackPanel { Spacing = 6, Children =
                {
                    V2Between(new TextBlock { Text = label, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, V2Chip(UiStrings.PageStyleQualityValid, V2ChipTone.Good)),
                    new TextBlock { Text = value, FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                    StyleDemo(desktopStyle, 180, 10),
                } }, UiStrings.PageStyleSurfaceDesktopFoot),
            (UiStrings.PageStyleSurfaceIsland, UiStrings.PageStyleSurfaceIslandHint,
                new StackPanel { Spacing = 6, Children =
                {
                    new Border { Background = new SolidColorBrush(ThemeColors.IslandPill()), CornerRadius = DesignTokens.RadiusPill, Padding = new Thickness(10, 6, 10, 6),
                        Child = new TextBlock { Text = $"Beacon  ·  {value}", Foreground = new SolidColorBrush(ThemeColors.IslandText()), FontSize = DesignTokens.FontCaption } },
                    new TextBlock { Text = $"{label}  ·  {value}", FontSize = DesignTokens.FontCaption + 1 },
                } }, UiStrings.PageStyleSurfaceIslandFoot),
            (UiStrings.PageStyleSurfaceBoard, UiStrings.PageStyleSurfaceBoardHint,
                new StackPanel { Spacing = 6, Children =
                {
                    V2Between(new TextBlock { Text = label, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, V2Chip(UiStrings.PageStyleQualityValid, V2ChipTone.Good)),
                    new TextBlock { Text = $"{UiStrings.PageStyleSurfaceBoardValue}  {value}", FontSize = DesignTokens.FontCaption + 1 },
                    new TextBlock { Text = UiStrings.PageStyleSurfaceBoardEvent, FontSize = DesignTokens.FontCaption, Foreground = new SolidColorBrush(ThemeColors.TextSecondary()) },
                } }, UiStrings.PageStyleSurfaceBoardFoot),
            (UiStrings.PageStyleSurfaceDetail, UiStrings.PageStyleSurfaceDetailHint,
                new StackPanel { Spacing = 6, Children =
                {
                    new TextBlock { Text = UiStrings.DetailSectionActions, FontSize = DesignTokens.FontCaption, Foreground = new SolidColorBrush(ThemeColors.TextSecondary()) },
                    new TextBlock { Text = $"{label}  ·  {value}", FontSize = DesignTokens.FontBody },
                    new TextBlock { Text = UiStrings.PageStyleSurfaceDetailNote, FontSize = DesignTokens.FontCaption, Foreground = new SolidColorBrush(ThemeColors.TextSecondary()) },
                } }, UiStrings.PageStyleSurfaceDetailFoot),
        ];
        for (var i = 0; i < surfaces.Length; i++)
        {
            var body = new StackPanel { Spacing = 10, Padding = new Thickness(12) };
            body.Children.Add(SurfaceHead(surfaces[i].Title, surfaces[i].HintText));
            body.Children.Add(surfaces[i].Body);
            body.Children.Add(new TextBlock
            {
                Text = surfaces[i].Foot,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
                TextWrapping = TextWrapping.Wrap,
            });
            var card = new Border
            {
                Padding = new Thickness(2),
                CornerRadius = DesignTokens.RadiusCard,
                Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
                BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
                BorderThickness = new Thickness(1),
                Child = body,
            };
            Grid.SetColumn(card, i);
            grid.Children.Add(card);
        }
        return grid;
    }

    private static UIElement SurfaceHead(string title, string hintText)
    {
        var head = new Grid { ColumnSpacing = 6 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock { Text = title, FontSize = DesignTokens.FontBody, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var hint = new TextBlock
        {
            Text = hintText,
            FontSize = DesignTokens.FontFootnote,
            Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Grid.SetColumn(hint, 1);
        head.Children.Add(hint);
        return head;
    }

    /// <summary>展示样式库：按真实 DisplayTemplateKinds/DataKinds 过滤出可用样式，不按数据源硬编码。</summary>
    private UIElement BuildStyleGallery()
    {
        (string Name, string Desc, UIElement Demo)[] cards =
        [
            (UiStrings.PageComponentsStyleBar, UiStrings.PageStyleBarDesc, StyleDemo("bar", 100, 10)),
            (UiStrings.PageStyleRing, UiStrings.PageStyleRingDesc, StyleDemo("ring", 24, 24)),
            (UiStrings.PageStyleNumber, UiStrings.PageStyleNumberDesc, StyleDemo("number", 60, 14)),
            (UiStrings.PageComponentsStylePool, UiStrings.PageStylePoolDesc, StyleDemo("pool", 24, 24)),
            (UiStrings.PageComponentsStyleAquarium, UiStrings.PageStyleAquariumDesc, StyleDemo("aquarium", 100, 10)),
            (UiStrings.PageComponentsStyleLine, UiStrings.PageComponentsCapStatusDesc, new TextBlock { Text = "●  构建失败", FontSize = DesignTokens.FontCaption + 1, Foreground = new SolidColorBrush(ThemeColors.StatusCrit()) }),
            (UiStrings.PageComponentsCapMultiWindow, UiStrings.PageComponentsCapMultiWindowDesc, new TextBlock { Text = "5h 65%  ·  周 38%", FontSize = DesignTokens.FontCaption }),
            (UiStrings.PageComponentsCapMultiMetric, UiStrings.PageComponentsCapMultiMetricDesc, new TextBlock { Text = "CPU 28%  ·  内存 62%  ·  磁盘 41%", FontSize = DesignTokens.FontCaption, TextWrapping = TextWrapping.Wrap }),
        ];
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (var i = 0; i < 4; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        for (var i = 0; i < 2; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        for (var i = 0; i < cards.Length; i++)
        {
            var body = new StackPanel { Spacing = 6, Padding = new Thickness(10) };
            body.Children.Add(new Border { Height = 28, Child = cards[i].Demo, VerticalAlignment = VerticalAlignment.Center });
            body.Children.Add(new TextBlock { Text = cards[i].Name, FontSize = DesignTokens.FontBody, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            body.Children.Add(new TextBlock
            {
                Text = cards[i].Desc,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                TextWrapping = TextWrapping.Wrap,
            });
            var card = new Border
            {
                Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
                BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
                BorderThickness = new Thickness(1),
                CornerRadius = DesignTokens.RadiusCard,
                Child = body,
            };
            Grid.SetRow(card, i / 4);
            Grid.SetColumn(card, i % 4);
            grid.Children.Add(card);
        }
        return grid;
    }

    /// <summary>其他数据呈现：按真实组件类型的 DataKinds 列出各类型及其可用样式口径（无进度就不画进度）。</summary>
    private UIElement BuildOtherDataCards()
    {
        var items = AllWidgetDescriptors()
            .Where(d => _runtime.Config.Widgets.Any(w => w.Type == d.Type))
            .Select(d =>
            {
                var widget = _runtime.Config.Widgets.First(w => w.Type == d.Type);
                var state = _runtime.Host.GetState(widget.Id);
                var kinds = d.DataKinds.Count == 0
                    ? UiStrings.PageComponentsCapStatus
                    : string.Join(" · ", d.DataKinds.Select(DisplayTemplateKinds.Describe));
                return (d.DisplayName, state?.Summary ?? "—", kinds);
            })
            .ToList();
        if (items.Count == 0)
        {
            items.Add((UiStrings.PageStylePreviewTitle, "—", UiStrings.PageComponentsCapStatus));
        }
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (var i = 0; i < 3; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        for (var i = 0; i < items.Count; i++)
        {
            var body = new StackPanel { Spacing = 6, Padding = new Thickness(12) };
            body.Children.Add(new TextBlock
            {
                Text = items[i].DisplayName,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            });
            body.Children.Add(new TextBlock
            {
                Text = items[i].Item2,
                FontSize = DesignTokens.FontHeader,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            });
            body.Children.Add(new TextBlock
            {
                Text = items[i].kinds,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                TextWrapping = TextWrapping.Wrap,
            });
            var card = new Border
            {
                Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
                BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
                BorderThickness = new Thickness(1),
                CornerRadius = DesignTokens.RadiusCard,
                Child = body,
            };
            Grid.SetRow(card, i / 3);
            Grid.SetColumn(card, i % 3);
            if (i / 3 >= grid.RowDefinitions.Count)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            grid.Children.Add(card);
        }
        return grid;
    }

    /// <summary>样式选择卡：小样图 + 名称 + 描述；选中态品牌粉描边（同数据来源服务卡语言）。</summary>
    private Button BuildStyleCard(string tag, string label, string desc, bool selected, bool wide = false)
    {
        var content = new StackPanel { Spacing = 8, Padding = new Thickness(2, 2, 2, 4) };
        // FIX：三档 demo 原始高度不同（bar=5px / pool=26px / aquarium=26px），
        // Viewbox 用 DownOnly 只缩不放 → 第一张视觉高度明显矮一截。统一固定 34px 容器并垂直居中，
        // 保证三张卡内容起点一致、卡片等高。Viewbox 仍负责窄列自适应宽度。
        content.Children.Add(new Border
        {
            Height = 34,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = new Viewbox
            {
                Child = StyleDemo(tag, 120, 26),
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left,
                MaxWidth = wide ? 420 : 240,
            },
        });
        content.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap, // FIX：长标题不换行会压到下面描述行（截图重叠根因）
        });
        content.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        var card = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch, // 三张卡在 Grid 同行内等高
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = DesignTokens.RadiusCard,
            BorderThickness = new Thickness(1),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(card, $"style-card-{tag}"); // 语言中性驱动锚
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, label);
        card.Background = SelectedCardBackground(selected);
        card.BorderBrush = new SolidColorBrush(selected ? ThemeColors.Brand() : ThemeColors.TextTertiary());
        card.Click += (_, _) =>
        {
            _stylePending = tag;
            _rightHost.Content = BuildStylePage();
        };
        _styleCardButtons[tag] = card;
        return card;
    }

    /// <summary>样式小样图（65% 演示）：XAML 简化画法，与 L0 tile 观感同词汇。</summary>
    private static UIElement StyleDemo(string tag, double width, double height)
    {
        var accent = ThemeColors.Brand();
        var track = ThemeColors.SurfaceCard();
        return tag switch
        {
            // 圆环：突出已用比例（与桌面 tile 同几何）
            "ring" => new Grid
            {
                Width = height,
                Height = height,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new Ellipse
                    {
                        Width = height,
                        Height = height,
                        Stroke = new SolidColorBrush(track),
                        StrokeThickness = 3,
                    },
                    new global::Microsoft.UI.Xaml.Shapes.Path
                    {
                        Width = height,
                        Height = height,
                        // RingGeometry 的坐标系是 L0 圆池的 16×16 DIP（PoolRadius=8）；不给 Stretch，
                        // Path 只按自然尺寸画在 24×24 框左上角，看起来就是一小段红色逗号。
                        Stretch = Stretch.Fill,
                        Data = PinTile.RingGeometry(0.65),
                        Stroke = new SolidColorBrush(accent),
                        StrokeThickness = 3,
                        StrokeLineJoin = global::Microsoft.UI.Xaml.Media.PenLineJoin.Round,
                    },
                },
            },
            // 数字卡：优先读精确值
            "number" => new TextBlock
            {
                Text = "65%",
                FontSize = DesignTokens.FontHeader,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(accent),
                VerticalAlignment = VerticalAlignment.Center,
            },
            // 横条：4DIP 圆角进度条
            "bar" => new Border
            {
                Width = width,
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(track),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Grid
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Width = width * 0.65,
                    Background = new SolidColorBrush(accent),
                    CornerRadius = new CornerRadius(2.5),
                },
            },
            // 圆形水位：圆池 + 底部水位
            "pool" => new Border
            {
                Width = height,
                Height = height,
                CornerRadius = new CornerRadius(height / 2),
                Background = new SolidColorBrush(track),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Grid
                {
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Height = height * 0.65,
                    Background = new SolidColorBrush(accent),
                },
            },
            // 注水桶：整桶横放，水从左往右灌
            _ => new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(height / 2),
                Background = new SolidColorBrush(track),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Grid
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Width = width * 0.65,
                    Background = new SolidColorBrush(accent),
                },
            },
        };
    }

    /// <summary>样式预览卡：标题行（Kimi 额度 65% 演示）+ 大样图 + 副行（周已用 38% · 剩余 62%）。</summary>
    private Border BuildStylePreview(string tag, int quality)
    {
        var widget = _runtime.Config.FindWidget(_focusWidgetId ?? "") ?? _runtime.Config.Widgets.FirstOrDefault();
        var label = widget is null ? UiStrings.PageStylePreviewTitle : ComponentCenterCatalog.ItemLabel(widget);
        var state = widget is null ? null : _runtime.Host.GetState(widget.Id);
        var summary = state?.Summary ?? "65%";
        var condition = quality switch
        {
            1 => UiStrings.PageStyleQualityEmpty,
            2 => UiStrings.PageStyleQualityOffline,
            3 => UiStrings.PageStyleQualityStale,
            _ => UiStrings.PageStyleQualityValid,
        };
        var tone = quality >= 2 ? V2ChipTone.Bad : quality == 1 ? V2ChipTone.Warn : V2ChipTone.Good;

        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(V2Between(
            new TextBlock { Text = label, FontSize = DesignTokens.FontSubtitle, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
            V2Chip(condition, tone)));
        if (quality > 0)
        {
            body.Children.Add(new TextBlock
            {
                Text = "—",
                FontSize = 26,
                Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
            });
            body.Children.Add(new TextBlock
            {
                Text = quality switch
                {
                    2 => UiStrings.PageStyleQualityOfflineDesc,
                    3 => UiStrings.PageStyleQualityStaleDesc,
                    _ => UiStrings.PageStyleQualityEmptyDesc,
                },
                FontSize = DesignTokens.FontCaption + 1,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        else
        {
            body.Children.Add(new TextBlock
            {
                Text = summary,
                FontSize = 26,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ThemeColors.Label()),
            });
            body.Children.Add(StyleDemo(tag, 300, tag == "pool" || tag == "ring" ? 28 : 14));
            body.Children.Add(new TextBlock
            {
                Text = UiStrings.PageStylePreviewNote,
                FontSize = DesignTokens.FontCaption + 1,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        return new Border
        {
            Padding = new Thickness(16),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
            Child = body,
        };
    }

    /// <summary>V2-STYLE-3：当前位置的继承说明——有组件焦点显示该位置实际档，否则提示选组件。</summary>
    private string CurrentStyleInheritNote()
    {
        if (_runtime.Config.FindWidget(_focusWidgetId ?? "") is null)
        {
            return UiStrings.PageStyleFollowNote; // 无组件焦点：当前写全局档
        }
        var raw = ProgressStyles.SurfaceOverride(_runtime.Config.FindWidget(_focusWidgetId!)!.Config, _styleSurface);
        return raw is null
            ? UiStrings.GalleryInheritFollow // 「跟随默认样式」
            : $"{SurfaceLabel(_styleSurface)}：{ProgressStyles.Resolve(raw)}";
    }

    /// <summary>样式卡选择保存（V2-STYLE-3）：有组件焦点→写该组件 config["progressStyle.{surface}"]，
    /// 无焦点→写全局 Appearance.ProgressStyle（原行为）。都经 SettingsApplied 重建相关宿主。</summary>
    private void ApplySurfaceStyleChoice(string tag)
    {
        var widget = _runtime.Config.FindWidget(_focusWidgetId ?? "");
        if (widget is null)
        {
            _runtime.Config.App.Appearance.ProgressStyle = tag;
            _runtime.Config.SaveApp();
        }
        else
        {
            // 按 Id 重取最新（窗开着别的面可能改过），只改当前位置键、其余位置保留
            var target = _runtime.Config.FindWidget(widget.Id)!;
            target.Config[ProgressStyles.SurfaceKeyPrefix + _styleSurface] = tag;
            _runtime.Config.UpsertWidget(target);
            _runtime.ReloadWidgets([target.Id]); // 岛/看板/详情读最新配置
        }
        SettingsApplied?.Invoke(); // PinTile 构造期读档；RefreshConfig 也补了传统面重解析
        _styleFeedbackText = UiStrings.PageStyleApplied(StyleLabel(tag));
        _styleFeedbackError = false;
        _rightHost.Content = BuildStylePage();
    }

    /// <summary>兼容旧调用入口：选择即应用（UIA/历史自动化使用）。</summary>
    private void SaveStyleFromCard(string tag) => ApplySurfaceStyleChoice(tag);

    /// <summary>V2-STYLE-3「恢复此处默认」：只清当前位置覆盖键，其余位置/组件级/全局档保留。</summary>
    private void ResetSurfaceStyle()
    {
        var widget = _runtime.Config.FindWidget(_focusWidgetId ?? "");
        if (widget is null)
        {
            _runtime.Config.App.Appearance.ProgressStyle = ProgressStyles.Bar;
            _runtime.Config.SaveApp();
        }
        else
        {
            var target = _runtime.Config.FindWidget(widget.Id)!;
            target.Config.Remove(ProgressStyles.SurfaceKeyPrefix + _styleSurface);
            _runtime.Config.UpsertWidget(target);
            _runtime.ReloadWidgets([target.Id]);
        }
        SettingsApplied?.Invoke();
        _styleFeedbackText = UiStrings.PageStyleResetDone;
        _styleFeedbackError = false;
        // 位置/组件焦点没变 → pendingKey 不变 → BuildStylePage 不会重同步 pending；这里显式按
        // 真实回落档重算，避免界面仍显示重置前的样式、再点 Apply 把刚恢复的样式写回去。
        _stylePending = CurrentSurfaceStyle();
        _rightHost.Content = BuildStylePage();
    }
}
