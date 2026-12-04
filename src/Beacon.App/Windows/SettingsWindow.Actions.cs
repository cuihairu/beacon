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
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Storage.Pickers;

namespace Beacon.App.Windows;

internal sealed partial class SettingsWindow
{
    // —— 页面：自定义动作（独占一页，UI/UX 审计：编辑器 8+ 字段与诊断/导入导出/通知规则混排一页时，
    // 动作表单占满首屏，把后半分组压出视口且无提示——一屏一模块） ——

    private UIElement BuildActionsPage()
    {
        var page = PageShell();
        var addAction = new Button { Content = UiStrings.PageActionsAdd };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(addAction, "actions-add");
        addAction.Click += (_, _) => _actionNameBox?.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
        page.Children.Add(V2PageHead(UiStrings.PageActionsTitle, UiStrings.PageActionsSubtitle, addAction));

        page.Children.Add(V2SectionHead(UiStrings.PageActionsOrigins, UiStrings.PageActionsOriginsNote));
        var origins = new Grid { ColumnSpacing = 10 };
        origins.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        origins.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        origins.Children.Add(BuildOriginCard(UiStrings.PageActionsOriginPassive, UiStrings.PageActionsOriginPassiveTag,
            UiStrings.PageActionsOriginPassiveFlow, UiStrings.PageActionsOriginPassiveDesc, 0));
        origins.Children.Add(BuildOriginCard(UiStrings.PageActionsOriginActive, UiStrings.PageActionsOriginActiveTag,
            UiStrings.PageActionsOriginActiveFlow, UiStrings.PageActionsOriginActiveDesc, 1));
        page.Children.Add(origins);
        page.Children.Add(new TextBlock
        {
            Text = UiStrings.PageActionsOriginsFooter,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
        });

        page.Children.Add(V2SectionHead(UiStrings.PageActionsSignals, UiStrings.PageActionsSignalsNote));
        page.Children.Add(BuildSignalActionTable());

        page.Children.Add(V2SectionHead(UiStrings.PageActionsLibrary, UiStrings.PageActionsLibraryNote));
        page.Children.Add(BuildActionEditorSection());

        page.Children.Add(V2SectionHead(UiStrings.PageActionsOutcome, UiStrings.PageActionsOutcomeNote));
        var outcome = new StackPanel { Spacing = 8 };
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        chips.Children.Add(V2Chip(UiStrings.PageActionsOutcomeSuccess, V2ChipTone.Good));
        chips.Children.Add(V2Chip(UiStrings.PageActionsOutcomeFailed, V2ChipTone.Bad));
        chips.Children.Add(V2Chip(UiStrings.PageActionsOutcomeCanceled));
        chips.Children.Add(V2Chip(UiStrings.PageActionsOutcomeTimeout, V2ChipTone.Warn));
        chips.Children.Add(V2Chip(UiStrings.PageActionsOutcomeUnsupported, V2ChipTone.Info));
        outcome.Children.Add(chips);
        outcome.Children.Add(new TextBlock
        {
            Text = UiStrings.PageActionsOutcomeDesc,
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        page.Children.Add(outcome);
        return page;
    }

    /// <summary>两种起点卡（状态在前 / 动作在前）：类型徽标 + 流程线 + 说明（v2 原型 origin-card 等价物）。</summary>
    private UIElement BuildOriginCard(string title, string tag, string flow, string desc, int column)
    {
        var card = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = DesignTokens.RadiusCard,
            Background = new SolidColorBrush(ThemeColors.SurfaceCard()),
            BorderBrush = new SolidColorBrush(ThemeColors.TextTertiary()),
            BorderThickness = new Thickness(1),
        };
        var body = new StackPanel { Spacing = 8 };
        var head = new Grid { ColumnSpacing = 8 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock { Text = title, FontSize = DesignTokens.FontBody, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var chip = new Border
        {
            Background = new SolidColorBrush(column == 0 ? ThemeColors.AccentFill() : ThemeColors.StatusWarn()),
            CornerRadius = DesignTokens.RadiusControl,
            Padding = new Thickness(6, 1, 6, 2),
            HorizontalAlignment = HorizontalAlignment.Right,
            Child = new TextBlock
            {
                Text = tag,
                FontSize = DesignTokens.FontFootnote,
                Foreground = new SolidColorBrush(ThemeColors.IconOnTint(column == 0 ? ThemeColors.AccentFill() : ThemeColors.StatusWarn())),
            },
        };
        Grid.SetColumn(chip, 1);
        head.Children.Add(chip);
        body.Children.Add(head);
        body.Children.Add(new TextBlock
        {
            Text = flow,
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.AccentText()),
            TextWrapping = TextWrapping.Wrap,
        });
        body.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = DesignTokens.FontFootnote + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
        });
        card.Child = body;
        Grid.SetColumn(card, column);
        return card;
    }

    /// <summary>信号 → 建议动作表：从真实 WidgetTypeDescriptor.Actions 派生的只读说明（不替用户决定）。
    /// 只读呈现「有哪些动作可用」，执行入口仍在组件行内/详情窗（副作用先确认）。</summary>
    private UIElement BuildSignalActionTable()
    {
        var descriptors = AllWidgetDescriptors().Where(d => WidgetActionCatalog.HasActions(d.Type)).Take(8).ToList();
        if (descriptors.Count == 0)
        {
            return V2Card(V2Row(UiStrings.PageActionsSignals, UiStrings.ActionsNoSignals, new TextBlock { Text = "—" }));
        }
        var rows = new List<FrameworkElement[]>();
        foreach (var descriptor in descriptors)
        {
            var capability = WidgetActionCatalog.Of(descriptor.Type);
            var labels = capability.BuiltIn.Select(UiStrings.ProviderStepBuiltIn)
                .Concat(capability.Configurable.Select(UiStrings.ActionTypeLabel));
            var actions = string.Join(" · ", labels);
            var signal = new StackPanel { Spacing = 2 };
            signal.Children.Add(new TextBlock { Text = descriptor.DisplayName, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            signal.Children.Add(new TextBlock
            {
                Text = descriptor.Type,
                FontSize = DesignTokens.FontCaption,
                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            });
            rows.Add([
                signal,
                new TextBlock { Text = actions, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = UiStrings.PageActionsSignalSurface, FontSize = DesignTokens.FontCaption + 1 },
                V2Chip(UiStrings.PageActionsConfirmRequired, V2ChipTone.Warn),
            ]);
        }
        return V2Table(
            [new GridLength(1.1, GridUnitType.Star), new GridLength(1.4, GridUnitType.Star), new GridLength(0.8, GridUnitType.Star), GridLength.Auto],
            [UiStrings.PageActionsSignalHeader, UiStrings.PageActionsSuggestHeader, UiStrings.PageActionsSurfaceHeader, UiStrings.PageActionsConfirmHeader],
            rows,
            narrow: IsNarrowPane());
    }

    // —— 页面：高级（诊断 + 导入导出 + 通知规则） ——

    private TextBlock? _advancedFeedback;

    private UIElement BuildAdvancedPage()
    {
        var page = PageShell();
        page.Children.Add(V2PageHead(UiStrings.PageAdvancedTitle, UiStrings.PageAdvancedSubtitle));

        page.Children.Add(V2SectionHead(UiStrings.PageAdvancedConfig));
        var rulesDetail = new TextBlock
        {
            Text = DescribeRules(),
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        var rulesButton = new Button { Content = UiStrings.PageAdvancedRulesOpen };
        rulesButton.Click += (_, _) => rulesDetail.Visibility = rulesDetail.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        var importExport = BuildImportExportSection();
        page.Children.Add(V2Card(
            V2Row(UiStrings.PageAdvancedImportExport, UiStrings.PageAdvancedImportExportDesc, importExport),
            V2Row(UiStrings.PageAdvancedRules, UiStrings.PageAdvancedRulesDesc, rulesButton, rulesDetail)));

        page.Children.Add(V2SectionHead(UiStrings.PageAdvancedDiagnostics));
        var resetLayout = new Button { Content = UiStrings.PageAdvancedResetLayout };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(resetLayout, "advanced-reset-layout");
        resetLayout.Click += async (_, _) =>
        {
            var dialog = new ContentDialog
            {
                Title = UiStrings.PageAdvancedResetConfirmTitle,
                Content = UiStrings.PageAdvancedResetConfirmContent,
                PrimaryButtonText = UiStrings.PageAdvancedResetLayout,
                CloseButtonText = UiStrings.ConnCancel,
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = _settingsRoot.XamlRoot,
            };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                var count = ResetDesktopLayout();
                if (_advancedFeedback is { } feedback)
                {
                    Feedback(feedback, UiStrings.PageAdvancedResetDone(count), error: false);
                }
            }
        };
        var logButton = new Button { Content = UiStrings.PageAdvancedLogOpen };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(logButton, "advanced-open-log");
        var logHint = new TextBlock
        {
            Text = UiStrings.ProviderDiagnoseHint,
            FontSize = DesignTokens.FontCaption,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        logButton.Click += (_, _) =>
        {
            logHint.Visibility = Visibility.Visible;
            OpenLogFolder();
        };
        page.Children.Add(V2Card(
            V2Row(UiStrings.PageAdvancedLog, UiStrings.PageAdvancedLogDesc, logButton, logHint),
            V2Row(UiStrings.PageAdvancedResetLayout, UiStrings.PageAdvancedResetLayoutDesc, resetLayout)));
        _advancedFeedback = new TextBlock
        {
            FontSize = DesignTokens.FontCaption + 1,
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_advancedFeedback, "advanced-feedback");
        page.Children.Add(_advancedFeedback);
        return page;
    }

    /// <summary>恢复默认布局（v2 原型 §advanced）：只重置 PinLayout 到默认锚点，不删连接/组件/隐藏集。</summary>
    private int ResetDesktopLayout()
    {
        var defaultLayout = new PinLayout
        {
            Monitor = MonitorService.Primary() is { } primary ? PinnedHostWindow.Identity(primary) : "",
            Anchor = PinAnchor.TopRight,
            OffsetDips = PinLayoutMath.DefaultOffset,
            Collapsed = false,
        };
        var count = 0;
        foreach (var widget in _runtime.Config.Widgets)
        {
            widget.PinLayout = defaultLayout;
            _runtime.Config.UpsertWidget(widget);
            count++;
        }
        _runtime.Config.Pins.Tiles.Clear();
        _runtime.Config.SaveApp();
        PinsChanged?.Invoke(); // L0 重建取新位置
        return count;
    }

    /// <summary>诊断日志入口：真打开日志目录，不再只是展开一段路径提示。</summary>
    private void OpenLogFolder()
    {
        var dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Beacon", "logs");
        try
        {
            System.IO.Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dir,
                UseShellExecute = true,
            });
            // 原型 JS:721 toast('已打开日志文件夹')：成功路径也给反馈，不能只有 catch 才说话。
            if (_advancedFeedback is { } feedback)
            {
                Feedback(feedback, UiStrings.PageAdvancedLogOpened, error: false);
            }
        }
        catch (System.Exception ex)
        {
            if (_advancedFeedback is { } feedback)
            {
                Feedback(feedback, UiStrings.PageAdvancedLogOpenFailed(ex.Message), error: true);
            }
        }
    }

    // —— 动作编辑器（自定义动作页全局库 / 向导步骤③按类型限定共用，actions.json；详情窗 ACTIONS 区按 widgetType 过滤出现）：
    // limitTypes 限定类型下拉只列该组件类型有意义的执行器（WidgetActionCatalog.Configurable）；
    // presetScope 预填作用域并让列表只列对该类型生效的动作 ——

    private UIElement BuildActionEditorSection(IReadOnlyList<string>? limitTypes = null, string? presetScope = null)
    {
        _actionListScope = presetScope;
        var types = limitTypes ?? ["http", "webhook", "local.command", "open.url", WidgetActionCatalog.WorkflowDispatchType];
        _actionTypeBox = new ComboBox { Header = UiStrings.ActionType };
        foreach (var type in types)
        {
            _actionTypeBox.Items.Add(new ComboBoxItem { Content = UiStrings.ActionTypeLabel(type), Tag = type });
        }
        _actionTypeBox.SelectedIndex = 0;
        _actionTypeBox.SelectionChanged += (_, _) => SyncActionFields();

        _actionNameBox = new TextBox { Header = UiStrings.ActionsName, PlaceholderText = UiStrings.ActionsNamePlaceholder };
        _actionConfirmBox = new ToggleSwitch { Header = UiStrings.ActionsConfirm, IsOn = true, OnContent = "", OffContent = "", Margin = new Thickness(0, 0, 8, 0) };
        // 作用范围三选一（原型 §actions）：所有组件 / 指定组件类型 / 指定连接；值控件随模式切换。
        _actionScopeModeBox = new ComboBox { Header = UiStrings.ActionsScopeMode, HorizontalAlignment = HorizontalAlignment.Stretch };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_actionScopeModeBox, "action-scope-mode-box");
        foreach (var (tag, label) in new[]
                 {
                     ("all", UiStrings.ActionsScopeAll),
                     ("type", UiStrings.ActionsScopeType),
                     ("connection", UiStrings.ActionsScopeConnection),
                 })
        {
            _actionScopeModeBox.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
        }
        _actionScopeModeBox.SelectionChanged += (_, _) => SyncActionScopeFields();

        var scopeTypeBox = new TextBox
        {
            Header = UiStrings.ActionsScopeType,
            PlaceholderText = "http.status / github.actions.runs …",
            Text = presetScope ?? "",
        };
        _actionScopeTypeBox = scopeTypeBox;
        var scopeConnectionBox = new ComboBox
        {
            Header = UiStrings.ActionsScopeConnection,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(scopeConnectionBox, "action-scope-connection-box");
        foreach (var connection in _runtime.Config.Connections)
        {
            scopeConnectionBox.Items.Add(new ComboBoxItem
            {
                Content = $"{UiStrings.NavModuleName(connection.Type)} · {connection.Id}",
                Tag = connection.Id,
            });
        }
        if (scopeConnectionBox.Items.Count > 0)
        {
            scopeConnectionBox.SelectedIndex = 0;
        }
        _actionScopeConnectionBox = scopeConnectionBox;
        _actionScopeModeBox.SelectedIndex = presetScope is { Length: > 0 } ? 1 : 0;
        SyncActionScopeFields();

        _actionUrlBox = new TextBox { Header = UiStrings.ActionsUrl, PlaceholderText = "http://192.168.5.9:8080/build" };
        _actionMethodBox = new TextBox { Header = UiStrings.ActionsMethod, PlaceholderText = "POST" };
        _actionBodyBox = new TextBox { Header = UiStrings.ActionsBody, PlaceholderText = "{\"job\":\"release\"}" };
        _actionCommandBox = new TextBox { Header = UiStrings.ActionsCommand, PlaceholderText = "C:\\build\\trigger.cmd" };
        _actionArgsBox = new TextBox { Header = UiStrings.ActionsArgs, PlaceholderText = "--job release" };
        _actionWorkDirBox = new TextBox { Header = UiStrings.ActionsWorkDir };
        // gh.workflow_dispatch：workflow 缺省可由组件状态 payload 回落（GitHubWorkflowArgs.Resolve），branch 缺省 main
        _actionWorkflowBox = new TextBox { Header = UiStrings.ActionsWorkflow, PlaceholderText = "ci.yml" };
        _actionBranchBox = new TextBox { Header = UiStrings.ActionsBranch, PlaceholderText = "main" };

        var save = new Button { Content = UiStrings.ActionsSave };
        save.Click += (_, _) => SaveAction();

        _actionFeedback = new TextBlock { FontSize = DesignTokens.FontBody, TextWrapping = TextWrapping.Wrap };
        _actionList = new StackPanel { Spacing = 4 };

        // SOURCES-UX：并排字段走等宽两列 Grid（MinWidth=0 防挤压），不再定宽横排留白/截断
        static Grid FieldRow(params FrameworkElement[] fields)
        {
            var grid = new Grid { ColumnSpacing = 10 };
            foreach (var _ in fields)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
            }
            for (var i = 0; i < fields.Length; i++)
            {
                Grid.SetColumn(fields[i], i);
                grid.Children.Add(fields[i]);
            }
            return grid;
        }

        var form = new StackPanel { Spacing = 8 };
        form.Children.Add(FieldRow(_actionTypeBox, _actionNameBox));
        form.Children.Add(FieldRow(_actionUrlBox, _actionMethodBox));
        form.Children.Add(_actionBodyBox);
        form.Children.Add(FieldRow(_actionCommandBox, _actionArgsBox));
        form.Children.Add(_actionWorkDirBox);
        form.Children.Add(FieldRow(_actionWorkflowBox, _actionBranchBox));
        // 值控件叠在同一格：切模式只显隐其一，不留空列；确认开关独立一行
        var scopeValue = new Grid();
        scopeValue.Children.Add(scopeTypeBox);
        scopeValue.Children.Add(scopeConnectionBox);
        form.Children.Add(FieldRow(_actionScopeModeBox, scopeValue));
        form.Children.Add(_actionConfirmBox);
        form.Children.Add(FieldHint(UiStrings.ActionsScope));
        // 主操作居右（WinUI 惯例），与连接表单同语言
        form.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DesignTokens.RowInline,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { save },
        });
        form.Children.Add(_actionFeedback);
        form.Children.Add(_actionList);
        SyncActionFields();
        RebuildActionList();
        return Card(form);
    }

    /// <summary>参数字段按类型显隐：http=URL/Method/Body；webhook=URL/Body；local.command=命令/参数/目录；open.url=URL；
    /// gh.workflow_dispatch=workflow/branch。</summary>
    private void SyncActionFields()
    {
        if (_actionTypeBox is null || _actionUrlBox is null)
        {
            return;
        }
        var type = TagOf(_actionTypeBox) ?? "http";
        SetVisible(_actionUrlBox, type is "http" or "webhook" or "open.url");
        SetVisible(_actionMethodBox, type == "http");
        SetVisible(_actionBodyBox, type is "http" or "webhook");
        SetVisible(_actionCommandBox, type == "local.command");
        SetVisible(_actionArgsBox, type == "local.command");
        SetVisible(_actionWorkDirBox, type == "local.command");
        var dispatch = type == WidgetActionCatalog.WorkflowDispatchType;
        SetVisible(_actionWorkflowBox, dispatch);
        SetVisible(_actionBranchBox, dispatch);
    }

    /// <summary>作用域值控件随模式显隐：all 不写任何作用域键，type/connection 各写对应参数。</summary>
    private void SyncActionScopeFields()
    {
        var mode = TagOf(_actionScopeModeBox) ?? "all";
        SetVisible(_actionScopeTypeBox, mode == "type");
        SetVisible(_actionScopeConnectionBox, mode == "connection");
    }

    private void SaveAction()
    {
        var type = TagOf(_actionTypeBox) ?? "http";
        var name = _actionNameBox?.Text.Trim() ?? "";
        if (name.Length == 0)
        {
            Feedback(_actionFeedback, UiStrings.ActionsNeedName, error: true);
            return;
        }
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var url = _actionUrlBox?.Text.Trim() ?? "";
        switch (type)
        {
            case "http" or "webhook" or "open.url" when url.Length == 0:
                Feedback(_actionFeedback, UiStrings.ActionsNeedUrl, error: true);
                return;
            case "http":
                parameters["url"] = url;
                parameters["method"] = _actionMethodBox?.Text.Trim() is { Length: > 0 } method ? method.ToUpperInvariant() : "GET";
                if (_actionBodyBox?.Text.Trim() is { Length: > 0 } body)
                {
                    parameters["body"] = body;
                }
                break;
            case "webhook":
                parameters["url"] = url;
                if (_actionBodyBox?.Text.Trim() is { Length: > 0 } hookBody)
                {
                    parameters["body"] = hookBody;
                }
                break;
            case "open.url":
                parameters["url"] = url;
                break;
            case "local.command":
                var command = _actionCommandBox?.Text.Trim() ?? "";
                if (command.Length == 0)
                {
                    Feedback(_actionFeedback, UiStrings.ActionsNeedCommand, error: true);
                    return;
                }
                parameters["command"] = command;
                if (_actionArgsBox?.Text.Trim() is { Length: > 0 } args)
                {
                    parameters["args"] = args;
                }
                if (_actionWorkDirBox?.Text.Trim() is { Length: > 0 } workDir)
                {
                    parameters["workingDirectory"] = workDir;
                }
                break;
            case WidgetActionCatalog.WorkflowDispatchType:
                // workflow 留空合法：执行时 GitHubWorkflowArgs.Resolve 回落到组件状态 payload（run 型组件自带）
                if (_actionWorkflowBox?.Text.Trim() is { Length: > 0 } workflow)
                {
                    parameters["workflow"] = workflow;
                }
                if (_actionBranchBox?.Text.Trim() is { Length: > 0 } branch)
                {
                    parameters["branch"] = branch;
                }
                break;
        }
        switch (TagOf(_actionScopeModeBox))
        {
            case "type" when _actionScopeTypeBox?.Text.Trim() is { Length: > 0 } scope:
                parameters["widgetType"] = scope; // 逗号分隔多值，ActionVisibility 按类型过滤
                break;
            case "connection" when TagOf(_actionScopeConnectionBox) is { Length: > 0 } connectionId:
                parameters["connection_id"] = connectionId; // ActionVisibility 按连接过滤
                break;
        }

        // 同名覆盖（再保存一次 = 编辑），Id 稳定可复现
        var id = $"action:{name.ToLowerInvariant().Replace(' ', '-')}";
        _runtime.Config.UpsertAction(new ActionConfig
        {
            Id = id,
            Type = type,
            Name = name,
            RequireConfirmation = _actionConfirmBox?.IsOn ?? true,
            Parameters = parameters,
        });
        _runtime.Config.SaveActions();
        SettingsApplied?.Invoke(); // 动作增删即时生效：悬浮 tile 下次打开详情窗即见按钮，不必等重启
        Feedback(_actionFeedback, UiStrings.ActionsSaved(name), error: false);
        RebuildActionList();
    }

    /// <summary>动作列表：自定义动作页=全局库（可删）；向导步骤③（_actionListScope 非空）=只列对当前组件类型
    /// 生效的动作（ActionVisibility 同口径，连接 DSL 声明的只读动作一并列出但不可删——源在连接目录 dsl 文件）。</summary>
    private void RebuildActionList()
    {
        if (_actionList is null)
        {
            return; // 页面未构建（其他页切走）
        }
        _actionList.Children.Clear();
        var scopeType = _actionListScope;
        var scopeConnection = scopeType is null ? "" : TagOf(_widgetConnectionBox) ?? "";
        var shown = 0;
        var candidates = _runtime.Config.Actions.Select(a => (a, true)); // 自定义动作页口径不变：只列用户库
        if (scopeType is not null)
        {
            candidates = candidates.Concat(_runtime.DslActions.Select(a => (a, false))); // 步骤③补列连接 DSL 只读动作
        }
        foreach (var (action, deletable) in candidates)
        {
            if (scopeType is not null && !ActionVisibility.IsVisible(action.Parameters, scopeType, scopeConnection))
            {
                continue;
            }
            shown++;
            var byType = action.Parameters.TryGetValue("widgetType", out var widgetType) && widgetType.Length > 0;
            var byConnection = action.Parameters.TryGetValue("connection_id", out var connectionId) && connectionId.Length > 0;
            string scope;
            if (scopeType is null)
            {
                // 全局库明确区分三种模式，不只标「限定/不限定」
                scope = byType ? $" · {UiStrings.ActionsScopeType}: {widgetType}"
                    : byConnection ? $" · {UiStrings.ActionsScopeConnection}: {ConnectionDisplayLabel(connectionId!)}"
                    : $" · {UiStrings.ActionsScopeAll}";
            }
            else
            {
                // 向导步骤③：本类型可见/本连接可见/全部可见
                scope = byType ? $" · {UiStrings.ProviderStepScopeType}"
                    : byConnection ? $" · {UiStrings.ActionsScopeConnection}"
                    : $" · {UiStrings.ProviderStepScopeAll}";
            }
            // SOURCES-UX：Grid 星号列放动作名（省略）+ Auto 列放删除，避免长名字把删除挤出
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock
            {
                Text = $"{(string.IsNullOrWhiteSpace(action.Name) ? UiStrings.ActionsUnnamed : action.Name)} · {UiStrings.ActionTypeLabel(action.Type)}{(action.RequireConfirmation ? $" · {UiStrings.ActionsNeedsConfirm}" : "")}{scope}",
                FontSize = DesignTokens.FontBody,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
            });
            if (deletable)
            {
                var delete = new Button { Content = UiStrings.CommonDelete, Padding = new Thickness(8, 2, 8, 2) };
                var captured = action;
                delete.Click += (_, _) =>
                {
                    _runtime.Config.RemoveAction(captured.Id);
                    _runtime.Config.SaveActions();
                    SettingsApplied?.Invoke(); // 删除同保存口径：详情窗按钮即时消失
                    RebuildActionList();
                };
                Grid.SetColumn(delete, 1);
                row.Children.Add(delete);
            }
            _actionList.Children.Add(row);
        }
        if (shown == 0)
        {
            _actionList.Children.Add(Hint(scopeType is null ? UiStrings.ActionsListEmpty : UiStrings.ProviderStepExistingNone));
        }
    }

    /// <summary>动作行的连接短句：人话模块名 + 连接 Id（同类型多连接可辨）；已删连接退 Id 本身。</summary>
    private string ConnectionDisplayLabel(string id)
    {
        var connection = _runtime.Config.Connections.FirstOrDefault(c => c.Id == id);
        return connection is null ? id : $"{UiStrings.NavModuleName(connection.Type)} · {connection.Id}";
    }

    // —— 页面：Provider 模块（GitHub / 智谱 GLM / 自定义 HTTP） ——

    private StackPanel? _sourceRecommend; // SET-UX-09：下一步推荐区（测试状态驱动重建）

    /// <param name="fromSources">SOURCES-UX：从「数据来源」页内嵌时外层 StatusRow 已显示服务名，
    /// 这里不再重复一遍图标+名字+状态，避免同名两次；独立导航（旧路径）仍自建页头。</param>
    private UIElement BuildProviderPage(ModuleDef module, bool fromSources = false)
    {
        var type = module.ConnectionType!;
        var connections = _runtime.Config.Connections.Where(c => c.Type == type).ToList();
        var widgets = _runtime.Config.Widgets
            .Where(w => _scopeDescriptors!.Any(d => d.Type == w.Type))
            .ToList();

        var page = PageShell();
        if (!fromSources)
        {
            page.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Children =
                {
                    MakeModuleIcon(module),
                    new StackPanel
                    {
                        Spacing = 2,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = module.DisplayName, FontSize = DesignTokens.FontDisplay, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                            new TextBlock
                            {
                                Text = ProviderStatus(module, connections, widgets.Count),
                                FontSize = DesignTokens.FontCaptionEmphasis,
                                Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
                                TextWrapping = TextWrapping.Wrap,
                            },
                        },
                    },
                },
            });
        }
        // SET-UX-09：页头直给能力一句话——用户不用先建连接才知道这页能读到什么
        page.Children.Add(Hint(ProviderReads(type)));
        // WIZARD-3STEP-1：三步步骤条（数据源 → 展示 → 动作），原型 03-sources 三段式；节点状态随连接测试、
        // 组件增删、类型选择刷新（RefreshProviderSteps），UIA 锚 provider-step-{source|display|action} + ItemStatus
        page.Children.Add(BuildProviderStepBar());

        // SOURCES-UX：步骤条已标「1. 数据源」，这里不再重复该大字，改用原型 §sources 的「连接设置」分区语言
        page.Children.Add(SectionTitle(UiStrings.PageSourcesConnectionsTitle));
        page.Children.Add(Hint(UiStrings.PageSourcesConnectionsNote));
        _connectionList = new StackPanel { Spacing = 6 };
        _connectionStateLabels.Clear(); // SET-UX-09：页面重建后旧 chip 引用作废
        foreach (var connection in connections)
        {
            _connectionList.Children.Add(MakeConnectionRow(connection));
        }
        if (connections.Count == 0)
        {
            _connectionList.Children.Add(Hint(ProviderEmptyHint(type)));
        }
        page.Children.Add(_connectionList);
        // SET-UX-09：下一步推荐区（行内测试点完就地重组；验证通过即出快速添加）
        _sourceRecommend = new StackPanel { Spacing = 8 };
        page.Children.Add(_sourceRecommend);
        RefreshSourceRecommend();
        page.Children.Add(BuildConnectionEditor(type));
        page.Children.Add(_connFeedback = new TextBlock { FontSize = DesignTokens.FontBody, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)), TextWrapping = TextWrapping.Wrap });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_connFeedback, "conn-feedback"); // UIA 取证：测试反馈文本可硬断言
        // Herald 私密 feed 的 token 本体走 DPAPI（herald:feed），组件里只留引用名——补上这个入口，
        // 否则用户只能把 token 粘到 API Key 框（写到 conn:{id}），永远取不到私密订阅。
        if (type == "herald")
        {
            page.Children.Add(SectionTitle(UiStrings.ConnHeraldFeedToken));
            page.Children.Add(BuildHeraldFeedTokenSection());
        }

        page.Children.Add(SectionTitle(UiStrings.ProviderWidgetsSection));
        _widgetList = new StackPanel { Spacing = 6 };
        foreach (var widget in widgets)
        {
            _widgetList.Children.Add(MakeWidgetRow(widget));
        }
        if (widgets.Count == 0)
        {
            _widgetList.Children.Add(Hint(UiStrings.WidgetEmpty));
        }
        page.Children.Add(_widgetList);
        page.Children.Add(BuildWidgetEditor());
        if (type == "bigmodel")
        {
            // 绑定流捷径（验收反馈：连上 GLM 却无组件可展示）——一条按钮从「连接就绪」直达「上板」
            var quick = new Button { Content = UiStrings.ProviderQuickGlm, HorizontalAlignment = HorizontalAlignment.Left };
            quick.Click += (_, _) => AddGlmQuotaExample();
            page.Children.Add(quick);
        }
        page.Children.Add(_widgetFeedback = new TextBlock { FontSize = DesignTokens.FontBody, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)), TextWrapping = TextWrapping.Wrap });
        // WIZARD-3STEP-1 步骤③：按步骤②选中的组件类型联动——有动作能力才展开（内置动作只读清单 + 本类型已生效动作
        // + 内嵌动作编辑器，作用域预填本类型）；两步组件显示「无可用动作」而非隐藏整步
        page.Children.Add(SectionTitle(UiStrings.ProviderActionsSection));
        page.Children.Add(BuildActionStep());
        // SET-UX-09：组件树编辑器收进折叠区（高级语义；编辑器无既有 UIA 锚，折叠不影响取证）
        page.Children.Add(new Expander
        {
            Header = UiStrings.ProviderTreeExpander,
            Content = BuildComponentTreeEditor(),
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });
        RefreshProviderSteps(); // 全部控件就位后定三节点状态（构建期 RefreshSourceRecommend 那次类型框尚未建）
        return page;
    }

    // —— WIZARD-3STEP-1：Provider 页三步向导 ——

    private enum ProviderStepState { Pending, Active, Done, Skipped }

    /// <summary>步骤条：三等分节点，每节点=顶部 3px 色条 + 标签；色/状态由 RefreshProviderSteps 刷。
    /// 标签 AutomationId=provider-step-{source|display|action}，ItemStatus=状态词（done/active/pending/skipped，CI 断言锚）。</summary>
    private UIElement BuildProviderStepBar()
    {
        var bar = new Grid { ColumnSpacing = DesignTokens.Space4 };
        _providerStepBars.Clear();
        _providerStepLabels.Clear();
        (string Key, string Label)[] nodes =
        [
            ("source", UiStrings.ProviderStepSource),
            ("display", UiStrings.ProviderStepDisplay),
            ("action", UiStrings.ProviderStepAction),
        ];
        for (var index = 0; index < nodes.Length; index++)
        {
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var stripe = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(ThemeColors.TextTertiary()),
            };
            var label = new TextBlock
            {
                Text = nodes[index].Label,
                FontSize = DesignTokens.FontCaptionEmphasis,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ThemeColors.TextTertiary()),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(label, $"provider-step-{nodes[index].Key}");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(label, nodes[index].Label);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(label, UiStrings.ProviderStepStateText("pending"));
            var cell = new StackPanel { Spacing = DesignTokens.Space4, Children = { stripe, label } };
            Grid.SetColumn(cell, index);
            bar.Children.Add(cell);
            _providerStepBars.Add(stripe);
            _providerStepLabels.Add(label);
        }
        return bar;
    }

    /// <summary>三节点状态：①数据源=有连接测试通过（ok；degraded 只是可达但受限，不算通过）即完成，否则进行中；
    /// ②展示=①未完成待定、有本类型组件即完成、否则进行中；③动作=①未完成待定、所选类型为两步组件则折叠（skipped）、否则进行中。</summary>
    private void RefreshProviderSteps()
    {
        if (_providerStepBars.Count == 0 || _scopeType is null)
        {
            return; // 非 Provider 页
        }
        var connections = _runtime.Config.Connections.Where(c => c.Type == _scopeType).ToList();
        var hasWidget = _runtime.Config.Widgets.Any(w => _scopeDescriptors!.Any(d => d.Type == w.Type));
        var sourceDone = connections.Any(c => _connectionTestStates.GetValueOrDefault(c.Id).State == "ok");
        var capability = TagOf(_widgetTypeBox) is { } selectedType ? WidgetActionCatalog.Of(selectedType) : null;
        ProviderStepState[] states =
        [
            sourceDone ? ProviderStepState.Done : ProviderStepState.Active,
            !sourceDone ? ProviderStepState.Pending : hasWidget ? ProviderStepState.Done : ProviderStepState.Active,
            !sourceDone ? ProviderStepState.Pending
                : capability is null || capability.IsTwoStep ? ProviderStepState.Skipped
                : ProviderStepState.Active,
        ];
        for (var index = 0; index < states.Length; index++)
        {
            var (color, stateKey, muted) = states[index] switch
            {
                ProviderStepState.Done => (ThemeColors.StatusOk(), "done", false),
                ProviderStepState.Active => (ThemeColors.Brand(), "active", false),
                ProviderStepState.Skipped => (ThemeColors.TextTertiary(), "skipped", true),
                _ => (ThemeColors.TextTertiary(), "pending", true),
            };
            _providerStepBars[index].Background = new SolidColorBrush(color);
            _providerStepLabels[index].Foreground = new SolidColorBrush(muted ? ThemeColors.TextSecondary() : color);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(_providerStepLabels[index], UiStrings.ProviderStepStateText(stateKey));
        }
    }

    /// <summary>步骤③面板：随步骤②类型框选择整体重建（类型变了动作能力就变了，半截输入不保留）。</summary>
    private UIElement BuildActionStep()
    {
        _actionStepPanel = new StackPanel { Spacing = 8 };
        RefreshActionStep();
        return _actionStepPanel;
    }

    private void RefreshActionStep()
    {
        if (_actionStepPanel is null)
        {
            return; // 非 Provider 页（类型框在常规/外观页不存在，不会走到）
        }
        _actionStepPanel.Children.Clear();
        if (TagOf(_widgetTypeBox) is not { } selectedType)
        {
            _actionStepPanel.Children.Add(Hint(UiStrings.ProviderStepPickTypeFirst));
            return;
        }
        var capability = WidgetActionCatalog.Of(selectedType);
        var descriptor = AllWidgetDescriptors().FirstOrDefault(d => d.Type == selectedType);
        _actionStepPanel.Children.Add(Hint($"{descriptor?.DisplayName ?? selectedType} · {selectedType}"));
        if (capability.IsTwoStep)
        {
            _actionStepPanel.Children.Add(Hint(UiStrings.ProviderStepNoActions));
            return;
        }
        if (capability.BuiltIn.Count > 0)
        {
            _actionStepPanel.Children.Add(Hint(UiStrings.ProviderStepBuiltInHeading));
            foreach (var builtIn in capability.BuiltIn)
            {
                _actionStepPanel.Children.Add(Hint("· " + UiStrings.ProviderStepBuiltIn(builtIn)));
            }
        }
        _actionStepPanel.Children.Add(Hint(UiStrings.ProviderStepExistingHeading));
        _actionStepPanel.Children.Add(Hint(UiStrings.ProviderStepAddHeading));
        _actionStepPanel.Children.Add(BuildActionEditorSection(capability.Configurable, selectedType));
    }

    /// <summary>SET-UX-09：类型能力一句话（这页能读到什么数据），页头下方直给。文案在 UiStrings provider.reads.*。</summary>
    private static string ProviderReads(string type) => UiStrings.ProviderReadsText(type);

    /// <summary>SET-UX-09：数据来源「下一步」推荐区，按会话测试状态重组。未验证→引导点测试；
    /// 失败→引导重试；降级→如实说明受限并引导手动添加；仅通过→快速添加（首个免必填组件的
    /// 位置单选 + 上板）。全部控件带 UIA 锚（source-*），场景 SH 断言链：chip 待验证 →
    /// 测试 → chip 通过 → 添加 → 去向。</summary>
    private void RefreshSourceRecommend()
    {
        if (_sourceRecommend is null)
        {
            return; // 非 Provider 页无推荐区
        }
        RefreshProviderSteps(); // WIZARD-3STEP-1：测试结论变化先刷步骤条（调用方已写 _connectionTestStates）
        _sourceRecommend.Children.Clear();
        var type = _scopeType;
        if (type is null)
        {
            return;
        }
        var connections = _runtime.Config.Connections.Where(c => c.Type == type).ToList();
        if (connections.Count == 0)
        {
            _sourceRecommend.Children.Add(Hint(UiStrings.ProviderRecEmpty));
            return;
        }
        var untested = connections.Where(c => _connectionTestStates.GetValueOrDefault(c.Id).State is not "ok" and not "degraded" and not "failed")
            .Select(c => c.Id).ToList(); // 补集口径：显式 saved（保存落账）也算待验证，清单不空括号
        var failed = connections.Where(c => _connectionTestStates.GetValueOrDefault(c.Id).State == "failed").Select(c => c.Id).ToList();
        // 降级只是「可达但受限」（凭据格式/限流/结构不全），不能冒充测试通过去一键上板；
        // 真实原因由 chip 与这里的提示直给，用户确认后走组件向导补必填字段。
        var degraded = connections.FirstOrDefault(c => _connectionTestStates.GetValueOrDefault(c.Id).State == "degraded");
        var usable = connections.Where(c => _connectionTestStates.GetValueOrDefault(c.Id).State == "ok").ToList();
        if (usable.Count == 0)
        {
            _sourceRecommend.Children.Add(Hint(degraded is not null
                ? UiStrings.ProviderRecDegraded(degraded.Id, ConnDetail(_connectionTestStates.GetValueOrDefault(degraded.Id).Detail))
                : failed.Count > 0
                    ? UiStrings.ProviderRecFailed(string.Join(UiStrings.CommonListSep, failed))
                    : UiStrings.ProviderRecUntested(string.Join(UiStrings.CommonListSep, untested))));
            return;
        }
        var descriptor = _scopeDescriptors?.FirstOrDefault(d => d.Fields.All(f => !f.Required));
        var app = _runtime.Config.App;
        var islandOn = StatusBarMode.Read(app) == StatusBarMode.Island;
        if (descriptor is null || (!descriptor.PinSupported && !islandOn))
        {
            _sourceRecommend.Children.Add(Hint(UiStrings.ProviderRecVerifiedManual));
            return;
        }
        var connection = usable[0];
        _sourceRecommend.Children.Add(new TextBlock
        {
            Text = UiStrings.ProviderRecQuickAdd(descriptor.DisplayName, connection.Id),
            FontSize = DesignTokens.FontBody,
            TextWrapping = TextWrapping.Wrap,
        });
        var desktopRadio = new Microsoft.UI.Xaml.Controls.RadioButton
        {
            Content = descriptor.PinSupported ? UiStrings.ProviderRecPinDesktop : UiStrings.ProviderRecPinDesktopUnsupported,
            IsEnabled = descriptor.PinSupported,
            IsChecked = descriptor.PinSupported,
            GroupName = "source-position",
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(desktopRadio, "source-pos-desktop");
        var islandRadio = new Microsoft.UI.Xaml.Controls.RadioButton
        {
            Content = islandOn ? UiStrings.ProviderRecIsland : UiStrings.ProviderRecIslandUnavailable,
            IsEnabled = islandOn,
            GroupName = "source-position",
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(islandRadio, "source-pos-island");
        if (!descriptor.PinSupported)
        {
            islandRadio.IsChecked = islandOn;
        }
        _sourceRecommend.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children = { desktopRadio, islandRadio },
        });
        var addButton = new Button { Content = UiStrings.ProviderRecAdd(descriptor.DisplayName), HorizontalAlignment = HorizontalAlignment.Left };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(addButton, "source-add-button");
        var recommendFeedback = new TextBlock { FontSize = DesignTokens.FontBody, Foreground = new SolidColorBrush(SeverityPalette.Rgb(255, 139, 148, 158)), TextWrapping = TextWrapping.Wrap };
        addButton.Click += (_, _) =>
        {
            addButton.IsEnabled = false; // SET-UX-09：重复提交不重复创建（继续添加走向导/组件中心）
            var toIsland = islandRadio.IsChecked == true;
            var id = $"{descriptor.Type}:{connection.Id}";
            for (var suffix = 2; _runtime.Config.FindWidget(id) is not null; suffix++)
            {
                id = $"{descriptor.Type}:{connection.Id}-{suffix}";
            }
            var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (descriptor.Fields.Any(f => f.Key == "label"))
            {
                config["label"] = connection.Id; // 额度卡显示名用连接 Id（一键语义：改名走向导）
            }
            _runtime.Config.UpsertWidget(new WidgetConfig
            {
                Id = id,
                Type = descriptor.Type,
                ConnectionId = connection.Id,
                RefreshTier = descriptor.SuggestedTier,
                Pinned = !toIsland, // 桌面位=钉选上板；岛位走 IslandComponents 白名单（不占桌面）
                Config = config,
            });
            if (toIsland)
            {
                ComponentCenterCatalog.SetIslandOnboarded(_runtime.Config.App, id, onboarded: true);
                _runtime.Config.SaveApp();
            }
            _runtime.ReloadWidgets([id]); // 挂载即拉数（与一键添加同口径：一次开即到位）
            _runtime.Logger?.LogInformation("快速添加：组件 {Id}（连接 {ConnectionId}，{Placement}）。", id, connection.Id, toIsland ? "悬浮岛" : "桌面钉选");
            RebuildWidgets();
            Feedback(recommendFeedback, toIsland
                ? UiStrings.ProviderRecSavedIsland(id)
                : UiStrings.ProviderRecSavedDesktop(id), error: false);
            PinsChanged?.Invoke();
            var gotoPlacement = new Button { Content = UiStrings.ProviderRecGotoPlacement, HorizontalAlignment = HorizontalAlignment.Left };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(gotoPlacement, "source-goto-placement");
            gotoPlacement.Click += (_, _) =>
            {
                OpenModule("components");
                FocusAnchor($"component-desktop-state-{id}"); // 直达该组件的桌面去向行（SET-UX-09 查看去向）
            };
            _sourceRecommend!.Children.Add(gotoPlacement);
        };
        _sourceRecommend.Children.Add(addButton);
        _sourceRecommend.Children.Add(recommendFeedback);
    }

    /// <summary>绑定流捷径：GLM 连接就绪后一键建 bigmodel.usage 组件——直接钉选上板（白板三连根因之一：
    /// 以前 Pinned=false 只建不钉，用户看到的是空板），并经 ReloadWidgets 立即拉取（一次开即到位）。</summary>
    private void AddGlmQuotaExample()
    {
        var connection = _runtime.Config.Connections.FirstOrDefault(c => c.Type == "bigmodel");
        if (connection is null)
        {
            Feedback(_widgetFeedback, UiStrings.ProviderQuickNoConnection, error: true);
            return;
        }
        var id = "bigmodel.usage:GLM";
        for (var suffix = 2; _runtime.Config.FindWidget(id) is not null; suffix++)
        {
            id = $"bigmodel.usage:GLM-{suffix}";
        }
        _runtime.Config.UpsertWidget(new WidgetConfig
        {
            Id = id,
            Type = BigModelWidgetDescriptors.UsageType,
            ConnectionId = connection.Id,
            RefreshTier = RefreshTiers.Ci,
            Pinned = true, // 一键即上板——「添加了组件板面却空白」比「多一步钉选」更伤
            Config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["label"] = "GLM" },
        });
        _runtime.Logger?.LogInformation("一键示例：组件 {Id} 已创建并钉选（连接 {ConnectionId}，端点 {Endpoint}）。", id, connection.Id, connection.Endpoint);
        _runtime.ReloadWidgets([id]); // 挂载即拉数：不等组循环，事件到达自动重渲
        RebuildWidgets();
        Feedback(_widgetFeedback, UiStrings.ProviderQuickSaved(id, connection.Id), error: false);
        PinsChanged?.Invoke();
    }

    private static string ProviderStatus(ModuleDef module, List<ConnectionConfig> connections, int widgetCount)
    {
        if (connections.Count == 0)
        {
            return UiStrings.ProviderStatusEmpty;
        }
        var enabled = connections.Count(c => c.Enabled);
        var state = enabled == 0 ? UiStrings.ProviderStatusDisabled
            : enabled == connections.Count ? UiStrings.ProviderStatusRunning
            : UiStrings.ProviderStatusPartial($"{enabled}/{connections.Count}");
        return UiStrings.ProviderStatusSummary(state, connections.Count, widgetCount);
    }

    private static string ProviderEmptyHint(string type) => UiStrings.ProviderEmptyHintText(type);
}
