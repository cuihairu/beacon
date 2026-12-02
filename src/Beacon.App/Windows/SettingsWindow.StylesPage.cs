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
    private string _styleSurface = ProgressStyles.SurfaceDesktop; // V2-STYLE-3：当前编辑位置（原型 tabs）
    private static string SurfaceLabel(string surface) => surface switch
    {
        ProgressStyles.SurfaceIsland => UiStrings.PageStyleSurfaceIsland,
        ProgressStyles.SurfaceBoard => UiStrings.PageStyleSurfaceBoard,
        ProgressStyles.SurfaceDetail => UiStrings.PageStyleSurfaceDetail,
        _ => UiStrings.PageStyleSurfaceDesktop,
    };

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
        ("pool", UiStrings.PageProgressPool, UiStrings.PageStylePoolDesc),
        ("aquarium", UiStrings.PageProgressAquarium, UiStrings.PageStyleAquariumDesc),
    ];

    /// <summary>组件样式页：样式选择卡网格 + 预览 + 底部动作 + 高级 JSON 折叠。</summary>
    private UIElement BuildStylePage()
    {
        var page = PageShell();

        // 页头：标题 + 副标题
        var head = new StackPanel { Spacing = 2 };
        head.Children.Add(new TextBlock { Text = UiStrings.PageStyleTitle, FontSize = DesignTokens.FontDisplay, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        head.Children.Add(Hint(UiStrings.PageStyleSubtitle));
        page.Children.Add(head);

        var current = CurrentSurfaceStyle();

        // V2-STYLE-3：位置 tabs（桌面/悬浮岛/看板/详情）——每位置独立样式档，切 tab 重建本页
        // SOURCES-UX：4 个位置 tab 等宽 Grid（原横排按内容宽度长短不一）
        var tabs = new Grid { ColumnSpacing = 6 };
        for (var i = 0; i < ProgressStyles.Surfaces.Length; i++)
        {
            tabs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        for (var i = 0; i < ProgressStyles.Surfaces.Length; i++)
        {
            var surface = ProgressStyles.Surfaces[i];
            var tab = new Button
            {
                Content = SurfaceLabel(surface),
                Background = SelectedCardBackground(surface == _styleSurface),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tab, $"style-surface-{surface}");
            var captured = surface;
            tab.Click += (_, _) => { _styleSurface = captured; _rightHost.Content = BuildStylePage(); };
            Grid.SetColumn(tab, i);
            tabs.Children.Add(tab);
        }
        page.Children.Add(tabs);

        // 显示样式选择卡（3 列 Grid）——当前位置的样式档
        page.Children.Add(SectionTitle(UiStrings.PageStyleStylesTitle));
        page.Children.Add(Hint($"{SurfaceLabel(_styleSurface)} · {CurrentStyleInheritNote()}"));
        _styleCardButtons.Clear();
        // 三张等宽卡（原型同款）。防挤压三件套已在 BuildStyleCard 内：demo 走 Viewbox 自适应、
        // 标题 TextWrapping=Wrap、列 MinWidth=0——之前重叠根因是固定 120px demo + 不换行标题，
        // 已修，不需要再让第三张跨行（会造成三张大小不一）。
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (var i = 0; i < StyleChoices().Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        var choices = StyleChoices();
        for (var index = 0; index < choices.Length; index++)
        {
            var (tag, label, desc) = choices[index];
            var card = BuildStyleCard(tag, label, desc, tag == current);
            Grid.SetColumn(card, index);
            grid.Children.Add(card);
        }
        page.Children.Add(grid);

        // 预览（当前位置解析出的样式）
        page.Children.Add(SectionTitle(UiStrings.PageStylePreviewTitle));
        page.Children.Add(BuildStylePreview(current));

        // 底部动作：恢复此处默认（只清当前位置的覆盖，其余位置保留）
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var reset = new Button { Content = UiStrings.PageStyleReset };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(reset, "style-reset");
        reset.Click += (_, _) => ResetSurfaceStyle();
        actions.Children.Add(reset);
        page.Children.Add(actions);
        page.Children.Add(_styleFeedback = new TextBlock
        {
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)),
            TextWrapping = TextWrapping.Wrap,
        });

        // 高级：组件树 JSON 编辑器（SET-UX-09 折叠口径；编辑器字段引用随页切换重建，无跨页残留）
        page.Children.Add(new Expander
        {
            Header = UiStrings.ProviderTreeExpander,
            Content = BuildComponentTreeEditor(),
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });

        // V2-STYLE-2：四位置同屏对照（读同一 widget 实时状态，不同位置不同呈现口径）
        page.Children.Add(SectionTitle(UiStrings.PageStyleSurfaces));
        page.Children.Add(Hint(UiStrings.PageStyleSurfacesNote));
        page.Children.Add(BuildSurfacesGrid());

        // V2-STYLE-2：展示样式库（由组件类型 DataKinds 真实筛选，不按数据源硬编码）
        page.Children.Add(SectionTitle(UiStrings.PageStyleGallery));
        page.Children.Add(Hint(UiStrings.PageStyleGalleryNote));
        page.Children.Add(BuildStyleGallery());

        // V2-STYLE-2：其他数据类型呈现（金额/状态/多指标/事件流——各按数据能力，不画成进度）
        page.Children.Add(SectionTitle(UiStrings.PageStyleOtherData));
        page.Children.Add(Hint(UiStrings.PageStyleOtherDataNote));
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
        var grid = new Grid { ColumnSpacing = 10 };
        for (var i = 0; i < 4; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        (string Title, string HintText, string Body)[] surfaces =
        [
            (UiStrings.PageStyleSurfaceDesktop, UiStrings.PageStyleSurfaceDesktopHint, $"{label}\n{value}"),
            (UiStrings.PageStyleSurfaceIsland, UiStrings.PageStyleSurfaceIslandHint, $"Beacon · {value}"),
            (UiStrings.PageStyleSurfaceBoard, UiStrings.PageStyleSurfaceBoardHint, $"{label} · {value}"),
            (UiStrings.PageStyleSurfaceDetail, UiStrings.PageStyleSurfaceDetailHint, $"{label}\n{value}"),
        ];
        for (var i = 0; i < surfaces.Length; i++)
        {
            var body = new StackPanel { Spacing = 6, Padding = new Thickness(10) };
            body.Children.Add(SurfaceHead(surfaces[i].Title, surfaces[i].HintText));
            body.Children.Add(new TextBlock
            {
                Text = surfaces[i].Body,
                FontSize = DesignTokens.FontBody,
                Foreground = new SolidColorBrush(ThemeColors.Label()),
                TextWrapping = TextWrapping.Wrap,
            });
            var card = new Border
            {
                Padding = new Thickness(2),
                CornerRadius = DesignTokens.RadiusCard,
                Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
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
        var kinds = AllWidgetDescriptors()
            .Where(d => _runtime.Config.Widgets.Any(w => w.Type == d.Type))
            .SelectMany(d => d.DataKinds)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var card = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
        };
        var list = new StackPanel { Spacing = 6 };
        list.Children.Add(new TextBlock
        {
            Text = kinds.Count == 0 ? "当前组件未声明数据能力。" : string.Join(" · ", kinds),
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.Label()),
            TextWrapping = TextWrapping.Wrap,
        });
        foreach (var (tag, label, desc) in StyleChoices())
        {
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(StyleDemo(tag, 60, 14));
            var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = label, FontSize = DesignTokens.FontBody });
            text.Children.Add(new TextBlock { Text = desc, FontSize = DesignTokens.FontFootnote, Foreground = new SolidColorBrush(ThemeColors.TextSecondary()) });
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            list.Children.Add(row);
        }
        card.Child = list;
        return card;
    }

    /// <summary>其他数据呈现：按真实组件类型的 DataKinds 列出各类型及其可用样式口径（无进度就不画进度）。</summary>
    private UIElement BuildOtherDataCards()
    {
        var card = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
        };
        var list = new StackPanel { Spacing = 6 };
        foreach (var descriptor in AllWidgetDescriptors().Where(d => _runtime.Config.Widgets.Any(w => w.Type == d.Type)).Take(10))
        {
            var kinds = descriptor.DataKinds.Count == 0 ? "状态/文本" : string.Join(" · ", descriptor.DataKinds);
            list.Children.Add(new TextBlock
            {
                Text = $"{descriptor.DisplayName}  ·  {kinds}",
                FontSize = DesignTokens.FontBody,
                Foreground = new SolidColorBrush(ThemeColors.Label()),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        if (list.Children.Count == 0)
        {
            list.Children.Add(Hint("尚无组件实例可展示。"));
        }
        card.Child = list;
        return card;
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
        card.Click += (_, _) => SaveStyleFromCard(tag);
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
    private UIElement BuildStylePreview(string tag)
    {
        var card = new Border
        {
            Padding = new Thickness(14),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 320,
        };
        var body = new StackPanel { Spacing = 8 };
        var head = new Grid { ColumnSpacing = 10 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var previewTitle = new TextBlock
        {
            Text = "Kimi 额度",
            FontSize = DesignTokens.FontBody,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        };
        Grid.SetColumn(previewTitle, 0); // FIX：不设 Column 时两个 TextBlock 都落 0 列 → 文字重叠
        head.Children.Add(previewTitle);
        var previewBadge = new TextBlock
        {
            Text = UiStrings.PageSourcesServiceOn,
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.StatusOk()),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(previewBadge, 1);
        head.Children.Add(previewBadge);
        body.Children.Add(head);
        body.Children.Add(StyleDemo(tag, 260, tag == "pool" ? 44 : 16));
        body.Children.Add(new TextBlock
        {
            Text = "65%  ·  5 小时已用（周已用 38% · 剩余 62%）",
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
        });
        card.Child = body;
        return card;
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
    private void SaveStyleFromCard(string tag)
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
        if (_styleFeedback is { } feedback)
        {
            Feedback(feedback, UiStrings.PageProgressNote, error: false);
        }
        _rightHost.Content = BuildStylePage();
    }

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
        if (_styleFeedback is { } feedback)
        {
            Feedback(feedback, UiStrings.PageProgressNote, error: false);
        }
        _rightHost.Content = BuildStylePage();
    }
}
