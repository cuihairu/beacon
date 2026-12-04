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
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Storage.Pickers;

namespace Beacon.App.Windows;

internal sealed partial class SettingsWindow
{
    // —— 页面：外观 ——

    // BEACON-THEME-002: theme card selector state (tag -> card chrome / corner check), rebuilt
    // together with the page; the dictionary is capped at the three fixed tags (system/light/dark).
    private readonly Dictionary<string, Button> _themeCards = [];
    private readonly Dictionary<string, TextBlock> _themeChecks = [];
    private UIElement? _appearanceLegacyContent;

    private const double ThemeCardPreviewHeight = 56;

    private UIElement BuildAppearancePage()
    {
        var page = PageShell();
        // 原型主面只留「主题」与「整体节奏」；旧配色/动效/密度/预览收进折叠区，锚点不丢。
        page.Children.Add(V2PageHead(UiStrings.PageAppearanceTitle, UiStrings.PageAppearanceSubtitle));
        page.Children.Add(V2SectionHead(UiStrings.PageThemeTitle));
        page.Children.Add(BuildThemeCardsSection());
        page.Children.Add(V2SectionHead(UiStrings.PageAppearanceRhythm));
        page.Children.Add(BuildAppearanceSection());
        // 折叠内容由 BuildAppearanceSection 统一构造（色卡 + 主题提示已并入，不再有恒不被选中的局部副本）。
        var advancedFold = new Expander
        {
            Header = UiStrings.PageAppearanceAdvanced,
            Content = _appearanceLegacyContent,
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        // 折叠区默认收起时内容不实化（CI 47233938052 G4 前置实证）——取证按此锚先展开再找内层锚
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(advancedFold, "appearance-advanced-fold");
        page.Children.Add(advancedFold);
        return page;
    }

    // —— 外观：主题卡片选择器（BEACON-THEME-002，样式语言取自原型 02-style.png 四卡网格） ——

    /// <summary>Three cards (follow system / light / dark), each a mini window preview + label +
    /// brand border + corner check on selection. Click/Invoke to switch, live effect via the THEME-001 chain.
    /// The container keeps the legacy "theme-box" automation anchor (search jump / CI forensics).</summary>
    private UIElement BuildThemeCardsSection()
    {
        // SOURCES-UX：3 张主题卡等宽 Grid（原固定 150 宽横排留白，与来源/样式卡语言不一致）
        var row = new Grid { ColumnSpacing = 10 };
        for (var i = 0; i < 3; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        var themeCards = new[] { ("system", UiStrings.PageThemeCardSystem), ("light", UiStrings.PageThemeCardLight), ("dark", UiStrings.PageThemeCardDark) };
        for (var i = 0; i < themeCards.Length; i++)
        {
            var card = BuildThemeCard(themeCards[i].Item1, themeCards[i].Item2);
            Grid.SetColumn(card, i);
            row.Children.Add(card);
        }
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(row, "theme-box"); // UIA 取证/搜索跳转锚（SET-UX-08 场景 SG 沿用）
        ApplyThemeCardSelection(NormalizeTheme(_runtime.Config.App.Theme)); // 首挂/页重建即按 config 现值高亮（重建后字典指向新卡）
        return row;
    }

    private Button BuildThemeCard(string tag, string label)
    {
        var check = new TextBlock
        {
            Text = "\uE73E", // Segoe checkmark glyph (U+E73E), corner badge on the selected card
            FontFamily = new FontFamily("Segoe Fluent Icons,Segoe MDL2 Assets"),
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.Brand()),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(DesignTokens.Space6, 0, 0, 0),
        };
        // UIA selection readback: a Collapsed element leaves the tree entirely, so "check found
        // by id" == "card selected" - the CI proxy for the selected state (no pattern on Border).
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(check, $"theme-check-{tag}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(check, UiStrings.PageThemeCheckName(label));
        var preview = tag == "system"
            ? PreviewSplit()
            : MiniPreview(dark: tag == "dark", outer: new CornerRadius(4));

        var grid = new Grid { RowSpacing = DesignTokens.Space6 };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ThemeCardPreviewHeight) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(preview, 0);
        grid.Children.Add(preview);
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        nameRow.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = DesignTokens.FontBody,
            Foreground = new SolidColorBrush(ThemeColors.TextPrimary()),
            VerticalAlignment = VerticalAlignment.Center,
        });
        nameRow.Children.Add(check);
        Grid.SetRow(nameRow, 1);
        grid.Children.Add(nameRow);
        // 原型 §336-338：每卡标签下带一行小字说明（随系统/浅色/深色）。
        var subRow = new TextBlock
        {
            Text = tag switch
            {
                "system" => UiStrings.PageThemeCardSystemSub,
                "light" => UiStrings.PageThemeCardLightSub,
                _ => UiStrings.PageThemeCardDarkSub,
            },
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetRow(subRow, 2);
        grid.Children.Add(subRow);

        // Real Button (not a Border): exposes InvokePattern for UIA/CI driving and keyboard
        // reachability. Coordinate clicks on a Border peer proved unreliable (UIA rect offset
        // vs real layout on high-DPI host, 3-click no-op empirically); nav-row Button.Invoke
        // is the proven channel in this codebase.
        var card = new Button
        {
            Padding = new Thickness(DesignTokens.Space8),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinWidth = 0,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(card, $"theme-card-{tag}"); // UIA 取证：卡片点选驱动
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, label);
        ToolTipService.SetToolTip(card, label);
        var captured = tag;
        card.Click += (_, _) => SaveThemeFromCard(captured);
        _themeCards[tag] = card;
        _themeChecks[tag] = check;
        return card;
    }

    /// <summary>Mini window mock: title bar strip + content surface + two text lines, in the fixed
    /// palette of the mode it represents (never the live theme — a light card must show light even
    /// while the app is dark, that is the point of the preview).</summary>
    private static Grid MiniPreview(bool dark, CornerRadius outer)
    {
        var background = dark ? SeverityPalette.Rgb(255, 31, 31, 31) : SeverityPalette.Rgb(255, 255, 255, 255);
        var bar = dark ? SeverityPalette.Rgb(255, 45, 45, 45) : SeverityPalette.Rgb(255, 241, 245, 249);
        var line = dark ? SeverityPalette.Rgb(255, 74, 74, 74) : SeverityPalette.Rgb(255, 203, 213, 225);

        var grid = new Grid { CornerRadius = outer };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var barRect = new Border { Background = new SolidColorBrush(bar), Height = 12 };
        Grid.SetRow(barRect, 0);
        grid.Children.Add(barRect);
        var body = new Border
        {
            Background = new SolidColorBrush(background),
            Child = new StackPanel
            {
                Margin = new Thickness(10, 8, 10, 0),
                Spacing = 5,
                Children =
                {
                    new Border { Height = 4, CornerRadius = new CornerRadius(2), Width = 96, HorizontalAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(line) },
                    new Border { Height = 4, CornerRadius = new CornerRadius(2), Width = 64, HorizontalAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(line) },
                },
            },
        };
        Grid.SetRow(body, 1);
        grid.Children.Add(body);
        return grid;
    }

    /// <summary>Follow-system card: light mock on the left half, dark mock on the right half.</summary>
    private static Grid PreviewSplit()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = MiniPreview(dark: false, outer: new CornerRadius(4, 0, 0, 4));
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);
        var right = MiniPreview(dark: true, outer: new CornerRadius(0, 4, 4, 0));
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }

    /// <summary>Refresh card chrome for the given tag (thick brand border + visible check on the
    /// selected card). Explicit call keeps cards in sync even when the theme flip is silent
    /// (system→light while the system already resolves light — ThemeRuntime.Apply stays quiet).</summary>
    private void ApplyThemeCardSelection(string tag)
    {
        foreach (var (key, card) in _themeCards)
        {
            var selected = key == tag;
            card.BorderThickness = new Thickness(1); // 与桌面状态条/V2Choice 同口径：换色不换厚度
            card.BorderBrush = new SolidColorBrush(selected ? ThemeColors.Brand() : ThemeColors.TextTertiary());
            card.Background = SelectedCardBackground(selected);
            if (_themeChecks.TryGetValue(key, out var check))
            {
                check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    /// <summary>BEACON-THEME-002: card-driven theme save — same two-stage live broadcast as the
    /// former combo path: ThemeRuntime.Apply flips the live IsDark source (Changed repaints static
    /// color surfaces), SettingsApplied re-applies root themes across the three live windows.</summary>
    private void SaveThemeFromCard(string theme)
    {
        _runtime.Config.App.Theme = NormalizeTheme(theme);
        ThemeRuntime.Apply(_runtime.Config.App.Theme, Application.Current.RequestedTheme == ApplicationTheme.Dark);
        _runtime.Config.SaveApp();
        ApplyThemeCardSelection(_runtime.Config.App.Theme);
        SettingsApplied?.Invoke();
    }

    /// <summary>Unknown/missing values fall back to follow-system (App constructor resolution).</summary>
    private static string NormalizeTheme(string? theme)
    {
        var value = (theme ?? "system").Trim().ToLowerInvariant();
        return value is "light" or "dark" ? value : "system";
    }

    // —— 外观：配色方案色卡组（BEACON-THEME-002，原型 02-style.png 可视化色卡语言） ——

    /// <summary>Six key UI colors as round swatches with hover names. Display-only: level colors
    /// stay customizable in the folded area below; this row is the at-a-glance palette of the
    /// current theme (re-resolved on page rebuild after a live theme flip).</summary>
    private UIElement BuildPaletteSection()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        foreach (var (name, color) in new[]
        {
            (UiStrings.PageThemeSwatchBrand, ThemeColors.Brand()),
            (UiStrings.PageThemeSwatchAccent, ThemeColors.AccentFill()),
            (UiStrings.PageThemeSwatchBackground, ThemeColors.Surface()),
            (UiStrings.PageThemeSwatchText, ThemeColors.TextPrimary()),
            (UiStrings.PageThemeSwatchSuccess, ThemeColors.StatusOk()),
            (UiStrings.PageThemeSwatchWarning, ThemeColors.StatusWarn()),
        })
        {
            var swatch = new Ellipse { Width = 28, Height = 28, Fill = new SolidColorBrush(color) };
            ToolTipService.SetToolTip(swatch, name); // hover shows the name (原型悬停显名)
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(swatch, name); // UIA 取证可读
            row.Children.Add(swatch);
        }
        return row;
    }

    // —— 外观：级别色编辑 + 动效档位与逐族预览（B-805，RFC §4.1/§6.2.8） ——

    private UIElement BuildAppearanceSection()
    {
        // 原型「整体节奏」三行：组件间距 / 动画 / 默认额度样式。旧颜色与动效强度、逐族预览
        // 收进 _appearanceLegacyContent（折叠区），UIA 锚点全部保留。
        var palette = new StackPanel { Spacing = 6 };
        foreach (var key in new[] { "info", "success", "warning", "error", "critical", "offline" })
        {
            var box = new TextBox
            {
                Header = UiStrings.PageThemeColorHeader(ColorLabel(key), DefaultHex(key)),
                Text = _runtime.Config.App.Appearance.SeverityColors.GetValueOrDefault(key, ""),
                PlaceholderText = DefaultHex(key),
                MaxWidth = 340,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var captured = key;
            box.LostFocus += (_, _) => SaveSeverityColor(captured, box.Text.Trim());
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(box, $"appearance-color-{key}");
            _colorBoxes[key] = box;
            palette.Children.Add(box);
        }
        var reset = new Button { Content = UiStrings.PageThemeReset };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(reset, "appearance-reset-button");
        reset.Click += (_, _) => ResetSeverityColors();

        _motionModeBox = new ComboBox { MaxWidth = 200 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_motionModeBox, "appearance-motion-mode-box");
        // 档位 tag 不变，只换 V2 显示标签（原型 §344：减少持续动画/完整动画/关闭动画）。
        foreach (var (value, label) in new[] { ("full", UiStrings.PageV2MotionModeFull), ("reduced", UiStrings.PageV2MotionModeReduced), ("off", UiStrings.PageV2MotionModeOff) })
        {
            var item = new ComboBoxItem { Content = label, Tag = value };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, $"motion-{value}");
            _motionModeBox.Items.Add(item);
        }
        _motionModeBox.SelectedIndex = Math.Max(0, IndexOfTag(_motionModeBox, _runtime.Config.App.Appearance.Motion.Mode));
        _motionModeBox.SelectionChanged += (_, _) => SaveMotion();

        _motionIntensitySlider = new Slider
        {
            Header = UiStrings.PageMotionIntensityHeader,
            Minimum = 0.5,
            Maximum = 2.0,
            StepFrequency = 0.1,
            Value = Math.Clamp(_runtime.Config.App.Appearance.Motion.Intensity, 0.5, 2.0),
            MaxWidth = 280,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_motionIntensitySlider, "appearance-motion-intensity");
        _motionIntensitySlider.ValueChanged += (_, _) => SaveMotion();

        _progressStyleBox = new ComboBox { MaxWidth = 240 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_progressStyleBox, "appearance-progress-style-box");
        foreach (var (value, label) in new[]
        {
            ("bar", UiStrings.PageProgressBar),
            ("ring", UiStrings.PageStyleRing),
            ("number", UiStrings.PageStyleNumber),
            ("pool", UiStrings.PageProgressPool),
            ("aquarium", UiStrings.PageProgressAquarium),
        })
        {
            var progressItem = new ComboBoxItem { Content = label, Tag = value };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(progressItem, $"progress-{value}");
            _progressStyleBox.Items.Add(progressItem);
        }
        _progressStyleBox.SelectedIndex = Math.Max(0, IndexOfTag(_progressStyleBox, _runtime.Config.App.Appearance.ProgressStyle));
        _progressStyleBox.SelectionChanged += (_, _) => SaveProgressStyle();

        _densityBox = new ComboBox { MaxWidth = 240 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_densityBox, "appearance-density-box");
        foreach (var (value, label) in new[]
        {
            ("regular", UiStrings.PageDensityRegular),
            ("compact", UiStrings.PageDensityCompact),
            ("spacious", UiStrings.PageDensitySpacious),
        })
        {
            var densityItem = new ComboBoxItem { Content = label, Tag = value };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(densityItem, $"density-{value}");
            _densityBox.Items.Add(densityItem);
        }
        _densityBox.SelectedIndex = Math.Max(0, IndexOfTag(_densityBox, _runtime.Config.App.Appearance.Density));
        _densityBox.SelectionChanged += (_, _) => SaveDensity();

        _previewLight = new Ellipse { Width = 24, Height = 24, Fill = new SolidColorBrush(SeverityPalette.Rgb(255, 63, 185, 80)) };
        _previewHost = Card(_previewLight, 12);
        _previewHost.HorizontalAlignment = HorizontalAlignment.Left;

        Button PreviewButton(string label, string family)
        {
            var button = new Button { Content = label };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, $"motion-preview-{family}");
            button.Click += (_, _) => PreviewMotion(family);
            return button;
        }

        var previewGrid = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        for (var i = 0; i < 3; i++)
        {
            previewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        }
        previewGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        previewGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var previewButtons = new[]
        {
            PreviewButton(UiStrings.PageMotionPreviewTransition, "transition"), PreviewButton(UiStrings.PageMotionPreviewFlash, "flash"), PreviewButton(UiStrings.PageMotionPreviewBreath, "breath"),
            PreviewButton(UiStrings.PageMotionPreviewPulse, "pulse"), PreviewButton(UiStrings.PageMotionPreviewSlide, "slide"), PreviewButton(UiStrings.PageMotionPreviewStop, "stop"),
        };
        for (var i = 0; i < previewButtons.Length; i++)
        {
            Grid.SetRow(previewButtons[i], i / 3);
            Grid.SetColumn(previewButtons[i], i % 3);
            previewGrid.Children.Add(previewButtons[i]);
        }
        Grid.SetRow(_previewHost, 1);
        Grid.SetColumnSpan(_previewHost, 3);
        previewGrid.Children.Add(_previewHost);

        _appearanceFeedback = new TextBlock { FontSize = DesignTokens.FontBody, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)), TextWrapping = TextWrapping.Wrap };
        var moreOptions = new Expander
        {
            Header = UiStrings.PageMotionMoreOptions,
            Content = new StackPanel { Spacing = 8, Children = { palette, reset, _motionIntensitySlider } },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(moreOptions, "appearance-more-options");

        var legacy = new StackPanel { Spacing = 8 };
        legacy.Children.Add(moreOptions);
        legacy.Children.Add(previewGrid);
        legacy.Children.Add(_appearanceFeedback);
        legacy.Children.Add(new TextBlock
        {
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            Text = UiStrings.PageMotionPreviewNote,
            TextWrapping = TextWrapping.Wrap,
        });
        legacy.Children.Add(new TextBlock
        {
            Text = UiStrings.PageProgressNote,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        legacy.Children.Add(Hint(UiStrings.PageDensityHint));
        // 六色卡与主题提示并入真实渲染的折叠内容：原 BuildAppearancePage 里的同名局部 legacy
        // 永远不被选中（Content 恒取 _appearanceLegacyContent），色卡 UIA 名锚从未真正渲染。
        legacy.Children.Add(BuildPaletteSection());
        legacy.Children.Add(new TextBlock
        {
            Text = UiStrings.PageThemeHint,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        _appearanceLegacyContent = legacy;

        return V2Card(
            V2Row(UiStrings.PageV2DensityHeader, UiStrings.PageV2DensityHint, _densityBox, semanticId: "hint.appearance.density"),
            V2Row(UiStrings.PageV2MotionHeader, UiStrings.PageAnimationDesc, _motionModeBox),
            V2Row(UiStrings.PageV2ProgressHeader, UiStrings.PageV2ProgressHint, _progressStyleBox, semanticId: "hint.appearance.progress"));
    }

    private void SaveSeverityColor(string key, string text)
    {
        var colors = _runtime.Config.App.Appearance.SeverityColors;
        if (text.Length == 0)
        {
            colors.Remove(key); // 留空 = 回落默认色表
        }
        else
        {
            var normalized = text.StartsWith('#') ? text : "#" + text;
            if (!PaletteResolver.TryParseHex(normalized, out _))
            {
                Feedback(_appearanceFeedback, UiStrings.PageThemeColorInvalid(ColorLabel(key)), error: true);
                return;
            }
            colors[key] = normalized;
        }
        _runtime.Config.SaveApp();
        Feedback(_appearanceFeedback, UiStrings.PageThemeColorSaved(ColorLabel(key)), error: false);
        SettingsApplied?.Invoke(); // App 侧重渲染托盘/胶囊/L0——改色即刻生效
    }

    private void ResetSeverityColors()
    {
        _runtime.Config.App.Appearance.SeverityColors.Clear();
        _runtime.Config.SaveApp();
        foreach (var (_, box) in _colorBoxes)
        {
            box.Text = "";
        }
        Feedback(_appearanceFeedback, UiStrings.PageThemeResetDone, error: false);
        SettingsApplied?.Invoke();
    }

    private void SaveMotion()
    {
        var motion = _runtime.Config.App.Appearance.Motion;
        motion.Mode = TagOf(_motionModeBox) ?? "reduced";
        motion.Intensity = _motionIntensitySlider.Value;
        _runtime.Config.SaveApp();
        // 状态去重（StateStore suppressUnchanged，已代决②）后「靠下一刷新 tick 重渲染」不再可靠：
        // mock/恒定值永不重发布 → 既有 tile 永不 Update → 呼吸起不来（场景 G7c 38960663429 实证 0 差分）。
        // 触发 SettingsApplied 重建 L0（同改色口径），新 PinTile 构造时按新档挂/摘动画。
        SettingsApplied?.Invoke();
    }

    /// <summary>额度显示方式（2026-10-10 用户令「设置里让用户自己选表现方式」；2026-10-11 用户令重设计后
    /// bar=4 DIP 圆角进度条 + NN% 读数为默认，pool=圆池注水为可选旧特效）。
    /// PinTile 构造时读 MotionEngine.ProgressStyle——状态去重后既有 tile 无重渲染时机，
    /// 保存即触发 SettingsApplied 重建 L0 让新样式即刻生效（同动效档口径）。</summary>
    private void SaveProgressStyle()
    {
        _runtime.Config.App.Appearance.ProgressStyle = TagOf(_progressStyleBox) ?? "bar";
        _runtime.Config.SaveApp();
        SettingsApplied?.Invoke();
    }

    /// <summary>界面密度（Phase 5 行 5）：regular 恒等 / compact ×0.75。组件化窗面（L3 Detail 等）构造时
    /// 读 Appearance.Density 经 DesignTokens.Spacing 缩放——同 progressStyle 的构造期实时读口径。</summary>
    private void SaveDensity()
    {
        _runtime.Config.App.Appearance.Density = TagOf(_densityBox) ?? "regular";
        _runtime.Config.SaveApp();
        // 密度是构造期读 DesignTokens.Spacing 的档位——不重建 L0 就要等重启才看到变化，
        // 与 progressStyle/动效档同口径：保存即触发 SettingsApplied 重建两宿主。
        SettingsApplied?.Invoke();
    }

    /// <summary>逐族预览（B-805）：与 L0 同一引擎，off 档内部即静止。</summary>
    private void PreviewMotion(string family)
    {
        switch (family)
        {
            case "transition":
                _motion.TransitionFill(_previewLight, SeverityPalette.Rgb(255, 248, 81, 73));
                break;
            case "flash":
                _motion.Flash(_previewHost);
                break;
            case "breath":
                _motion.StartBreathing(_previewLight);
                break;
            case "pulse":
                _motion.StartPulse(_previewLight, 24);
                break;
            case "slide":
                _motion.SlideIn(_previewHost);
                break;
            case "stop":
                _motion.StopLoops(_previewLight);
                _motion.StopLoops(_previewHost);
                break;
        }
    }
    /// <summary>级别色名（page.theme.color.{key}，I18N-SETTINGS-1 批 4：UiStrings 单源，未知键退键名）。</summary>
    private static string ColorLabel(string key) => UiStrings.PageThemeColorName(key);

    private static string DefaultHex(string key)
    {
        return key.ToLowerInvariant() switch
        {
            "success" => PaletteResolver.V2SuccessDark,
            "info" => PaletteResolver.V2InfoDark,
            "warning" => PaletteResolver.V2WarningDark,
            "error" or "critical" => PaletteResolver.V2ErrorDark,
            _ => PaletteResolver.V2Offline,
        };
    }
}
