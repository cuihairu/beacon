using Beacon.App.Components;
using Beacon.App.Infrastructure;
using Beacon.App.Services;
using Beacon.Core.Abstractions;
using Beacon.Core.Events;
using Beacon.Core.Models;
using Beacon.Core.Selectors;
using Beacon.Core.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Graphics;

namespace Beacon.App.Windows;

public sealed partial class QuickPanelWindow
{
    // v2 看板：通知区默认收起，给最近事件让出主区高度；展开态记忆在当前窗口实例内。
    private bool _notificationsExpanded;

    /// <summary>状态脚条（方案 A/B 同款）：运行中（InProgress）与正常（Normal）计数，含色点；
    /// 文案在 ApplyStrings/UpdateFooter 双挂（语言切换与状态刷新各自触达）。</summary>
    private void UpdateFooter()
    {
        var running = 0;
        var ok = 0;
        foreach (var state in _states.Values)
        {
            switch (QuickPanelSections.Resolve(state))
            {
                case QuickPanelSection.InProgress:
                    running++;
                    break;
                case QuickPanelSection.Normal:
                    ok++;
                    break;
            }
        }
        FooterRunning.Text = string.Format(UiStrings.BoardFooterRunning, running);
        FooterOk.Text = string.Format(UiStrings.BoardFooterOk, ok);
    }

    /// <summary>v2 通知区默认收起：只留标题行；展开时给通知列表剩余高度。</summary>
    private void OnToggleNotifications(object sender, RoutedEventArgs e)
    {
        _notificationsExpanded = !_notificationsExpanded;
        UpdateNotificationsVisibility();
    }

    private void UpdateNotificationsVisibility()
    {
        NotificationContent.Visibility = ComponentLayout.When(_notificationsExpanded);
        NotificationsRow.Height = _notificationsExpanded
            ? new GridLength(2, GridUnitType.Star)
            : GridLength.Auto;
        NotificationsToggleButton.Content = _notificationsExpanded
            ? UiStrings.BoardNotificationsCollapse
            : UiStrings.BoardNotificationsExpand;
    }

    /// <summary>
    /// B-601 通知中心：渲染 NotificationEngine.Records（旧→新 → 界面新→旧）。
    /// 记录由 notifications.json 水合跨重启；单击单条标已读，「全部已读」一键清；
    /// 无跳转（记录的 Widget 可能已删，链接语义交给 L3 详情）。
    /// </summary>
    private void RebuildNotifications()
    {
        var records = _runtime.Notifications.Records;
        NotificationList.Items.Clear();
        foreach (var record in records.Reverse().Where(MatchesNotificationFilter))
        {
            NotificationList.Items.Add(MakeNotificationRow(record));
        }
        // B1：列表装入所有记录（含已读）——通知中心保留历史可读；「全部已读」不改列表，改由独立 banner 反馈。
        // 四态：无记录=NotificationsEmpty「暂无通知」；有记录有未读=列表且 banner 隐藏；
        // 有记录全已读=列表仍显示 + banner「通知已全部已读」；过滤无匹配=NotificationsEmpty 清除过滤提示。
        var emptyList = NotificationList.Items.Count == 0;
        NotificationsEmpty.Visibility = ComponentLayout.When(emptyList);
        NotificationsEmpty.Text = _activeSource is not null
            ? UiStrings.BoardFilterEmpty
            : UiStrings.BoardNotificationsNone;
        var unread = _runtime.Notifications.UnreadCount;
        NotificationsAllRead.Visibility = ComponentLayout.When(records.Count > 0 && unread == 0 && !emptyList);
        UnreadBadge.Visibility = unread > 0 ? Visibility.Visible : Visibility.Collapsed;
        UnreadCount.Text = unread.ToString();
    }

    /// <summary>通知按来源过滤（用户单①）：记录只带 SourceWidgetId，经 config 反查组件类型取来源键；
    /// 组件已删的记录在过滤态不出现（无类可归），全览态照常。</summary>
    private bool MatchesNotificationFilter(NotificationRecord record)
        => _activeSource is null
           || (_runtime.Config.FindWidget(record.SourceWidgetId) is { } widget
               && QuickPanelFilter.SourceKey(widget.Type) == _activeSource);

    private ListViewItem MakeNotificationRow(NotificationRecord record)
    {
        var dot = new Ellipse
        {
            Width = 8,
            Height = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Fill = new SolidColorBrush(_palette.SeverityColor(record.Severity)),
        };
        var time = new TextBlock
        {
            Text = record.Timestamp.ToLocalTime().ToString("MM-dd HH:mm"),
            Foreground = new SolidColorBrush(ThemeColors.TextSecondary()),
            FontSize = DesignTokens.FontCaption,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var title = new TextBlock
        {
            Text = record.Title,
            Foreground = new SolidColorBrush(ThemeColors.TextPrimary()),
            FontSize = DesignTokens.FontBody,
            // 窄窗（最小 520 - 左栏 296）下标题必须参与星号列收缩，不能固定 MaxWidth 被窗缘裁切。
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = record.Read ? FontWeights.Normal : FontWeights.SemiBold,
        };
        var spacing = DesignTokens.Spacing(7, _runtime.Config.App.Appearance.Density);
        var row = new Grid { ColumnSpacing = spacing };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        Grid.SetColumn(dot, 0);
        Grid.SetColumn(time, 1);
        Grid.SetColumn(title, 2);
        row.Children.Add(dot);
        row.Children.Add(time);
        row.Children.Add(title);
        return new ListViewItem { Content = row, Padding = new Thickness(2, 2, 2, 2), Tag = record };
    }

    private void OnNotificationItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ListViewItem { Tag: NotificationRecord { Read: false } record })
        {
            _runtime.Notifications.MarkRead(record.Id); // RecordsChanged 不进总线，直接重画
            RebuildNotifications();
        }
    }

    private void OnMarkAllRead(object sender, RoutedEventArgs e)
    {
        _runtime.Notifications.MarkAllRead();
        RebuildNotifications();
    }

    /// <summary>行激活统一入口：人手 ItemClick 与 UIA Invoke 同链（B-603）。Tag 两形态——状态区行带
    /// WidgetState、RECENT 行带 RecentEvent 事件壳——都解析到底层 state 后走 DetailRequested 唯一订阅。</summary>
    private void OpenDetailFromRow(ListViewItem? item)
    {
        if (item?.Tag switch
        {
            WidgetState state => state,
            RecentEvent evt => evt.State,
            _ => null,
        } is { } target)
        {
            DetailRequested?.Invoke(target);
        }
    }

    private void OnStateItemClick(object sender, ItemClickEventArgs e) => OpenDetailFromRow(e.ClickedItem as ListViewItem);

    private void OnRecentItemClick(object sender, ItemClickEventArgs e) => OpenDetailFromRow(e.ClickedItem as ListViewItem);

    /// <summary>
    /// v2 看板行内动作（原型 .action-inline）：目标优先「失败构建」（Error + run_id），
    /// 回落最近一条状态；无失败 run 时「重跑」禁用（不造假动作）。状态事件重建时同步刷新。
    /// </summary>
    private void UpdateBoardActionRow()
    {
        var failedRun = _states.Values.FirstOrDefault(s =>
            s.Severity >= Severity.Error && s.Payload.ContainsKey("run_id"));
        _boardActionTarget = failedRun
            ?? _states.Values.OrderByDescending(s => s.FetchedAt).FirstOrDefault();
        var canRerun = failedRun is not null;
        var hasTarget = _boardActionTarget is not null;
        // 只有真的存在可重跑的失败任务时才出动作条；「打开详情」是列表行本来就有的下钻能力，
        // 不该在无事可做时占一整条白卡（旧版看板没有这排按钮，v2 动作只在有动作时出现）。
        BoardActionRow.Visibility = ComponentLayout.When(canRerun || _boardActionRunning);
        BoardRerunButton.Visibility = ComponentLayout.When(canRerun || _boardActionRunning);
        BoardDetailButton.Visibility = ComponentLayout.When(canRerun || _boardActionRunning);
        BoardActionResult.Visibility = ComponentLayout.When(canRerun || _boardActionRunning);
        BoardRerunButton.IsEnabled = canRerun && !_boardActionRunning;
        BoardDetailButton.IsEnabled = hasTarget && !_boardActionRunning;

        var chipColor = _palette.SeverityColor(canRerun ? Severity.Warning : Severity.Success);
        BoardActionChip.Background = new SolidColorBrush(ThemeColors.Halo(chipColor, IsDarkTheme ? (byte)56 : (byte)34));
        BoardActionChipText.Foreground = new SolidColorBrush(chipColor);
        BoardActionChipText.Text = canRerun ? UiStrings.BoardActionNeedsConfirm : UiStrings.BoardActionNone;
        if (!_boardActionRunning)
        {
            BoardActionResult.Text = canRerun ? UiStrings.BoardActionIdle : string.Empty;
        }
    }

    private async void OnBoardRerun(object sender, RoutedEventArgs e)
    {
        if (_boardActionRunning
            || _boardActionTarget is not { } state
            || !state.Payload.TryGetValue("run_id", out var runId)
            || _runtime.Config.FindWidget(state.WidgetId) is not { } widget)
        {
            return;
        }
        var repo = widget.Config.GetValueOrDefault("repo") ?? "";
        var dialog = new ContentDialog
        {
            XamlRoot = ((FrameworkElement)Content).XamlRoot,
            Title = UiStrings.DetailDialogTitle,
            Content = UiStrings.DetailConfirmRerun(runId, repo),
            PrimaryButtonText = UiStrings.DetailDialogOk,
            CloseButtonText = UiStrings.DetailDialogCancel,
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }
        await RunBoardActionAsync(new ActionConfig
        {
            Id = $"{state.WidgetId}.rerun",
            Type = "gh.workflow_rerun",
            RequireConfirmation = false, // 窗内 ContentDialog 已确认，不重复走 Runner 确认通道
            Parameters = new Dictionary<string, string>(widget.Config, StringComparer.OrdinalIgnoreCase),
        }, state);
    }

    private void OnBoardOpenDetail(object sender, RoutedEventArgs e)
    {
        if (_boardActionTarget is { } state && !_boardActionRunning)
        {
            DetailRequested?.Invoke(state);
        }
    }

    private async Task RunBoardActionAsync(ActionConfig action, WidgetState state)
    {
        if (_boardActionRunning)
        {
            return;
        }
        _boardActionRunning = true;
        BoardActionRow.Visibility = Visibility.Visible;
        BoardActionResult.Visibility = Visibility.Visible;
        BoardRerunButton.IsEnabled = false;
        BoardDetailButton.IsEnabled = false;
        BoardActionResult.Text = UiStrings.DetailExecuting;
        try
        {
            var result = await _runtime.Actions.ExecuteAsync(action, new ActionExecutionContext { SourceState = state });
            var prefix = result.Outcome switch
            {
                ActionOutcome.Succeeded => "✓",
                ActionOutcome.Cancelled => "⊘",
                ActionOutcome.TimedOut => "⏱",
                ActionOutcome.Unsupported => "？",
                _ => "✗",
            };
            BoardActionResult.Text = $"{prefix} {result.Message}";
        }
        catch (Exception exception)
        {
            BoardActionResult.Text = $"✗ {exception.Message}";
        }
        finally
        {
            _boardActionRunning = false;
            UpdateBoardActionRow();
        }
    }

    /// <summary>右键 Pin/Unpin：仅 PinSupported 类型可钉（B-702 两入口一致性），落 widgets.json。</summary>
    private void PinWidget(string widgetId)
    {
        var widget = _runtime.Config.FindWidget(widgetId);
        if (widget is null || _runtime.Resolver.Resolve(widget.Type)?.Descriptor.PinSupported != true)
        {
            return; // 非准入类型不可钉
        }
        widget.Pinned = !widget.Pinned;
        _runtime.Config.UpsertWidget(widget);
        _runtime.ReloadWidgets(widget.Pinned ? [widgetId] : null); // 开钉=重建注册+立即拉数（与设置页钉开关同口径）
        PinsChanged?.Invoke();
    }
}
