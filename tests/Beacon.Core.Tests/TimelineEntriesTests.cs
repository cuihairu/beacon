using Beacon.Core.Selectors;
using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>
/// PANEL-UPGRADE-1 看板事件动态（TimelineEntries.Board）：来源过滤（QuickPanelFilter 同口径）、
/// 时刻降序、截断保留最新、字段逐行映射。通知时间线 Of 既有口径在 ComponentDataTests。
/// 批 5a：来源位=SourceLabel 显示名（随语言，断言经同一函数取期望，不写死中文）；过滤键=稳定键。
/// </summary>
public class TimelineEntriesTests
{
    private static WidgetState State(string widgetId, string widgetType, Severity severity, string summary)
        => new()
        {
            WidgetId = widgetId,
            WidgetType = widgetType,
            ConnectionId = "conn-1",
            Severity = severity,
            Summary = summary,
        };

    private static BoardEvent Event(int second, string widgetId, string widgetType, Severity severity, string summary)
        => new(
            new DateTimeOffset(2026, 11, 5, 10, 0, second, TimeSpan.Zero),
            State(widgetId, widgetType, severity, summary),
            QuickPanelFilter.SourceLabel(widgetType));

    [Fact]
    public void Board_EmptyEvents_ReturnsEmpty()
        => Assert.Empty(TimelineEntries.Board([]));

    // —— 事件时点读数（SET-UX-07 ③「时间线保留事件发生时的读数」） ——

    [Fact]
    public void Board_KeepsEventTimeReadingFromSnapshotPayload()
    {
        // 快照 payload 带该时刻的窗口读数：行面 Reading=结构化读数（WidgetValueHint.Structured 单源）
        var quota = State("w-1", "kimi.coding", Severity.Warning, "Kimi") with
        {
            Payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["rolling_percent"] = "65.4",
                ["weekly_percent"] = "38",
            },
        };
        var rows = TimelineEntries.Board([new BoardEvent(DateTimeOffset.Now, quota, "Kimi")]);

        var row = Assert.Single(rows);
        Assert.Equal("65.4%/5h 38%/w", row.Reading); // 事件时点读数（5h 65% / 周 38% 验收口径的载体）
    }

    [Fact]
    public void Board_StatusOnlySnapshot_ReadingStaysNull()
    {
        // 纯状态组件：无结构化读数不渲染读数位（不拿摘要截断造读数——不造数口径）
        var rows = TimelineEntries.Board([Event(1, "w-ci", "github.actions.runs", Severity.Success, "ci ok")]);

        var row = Assert.Single(rows);
        Assert.Null(row.Reading);
    }

    [Fact]
    public void Board_OrdersNewestFirst_RegardlessOfInputOrder()
    {
        BoardEvent[] events =
        [
            Event(30, "w-a", "machine.cpu", Severity.Success, "late"),
            Event(1, "w-a", "machine.cpu", Severity.Warning, "early"),
            Event(15, "w-a", "machine.cpu", Severity.Error, "mid"),
        ];

        var rows = TimelineEntries.Board(events);

        Assert.Equal(["late", "mid", "early"], rows.Select(row => row.Summary).ToList());
    }

    [Fact]
    public void Board_ActiveSource_FiltersOtherSourcesOut()
    {
        BoardEvent[] events =
        [
            Event(1, "w-ci", "github.actions.runs", Severity.Success, "ci ok"),
            Event(2, "w-pr", "github.pull_requests", Severity.Warning, "pr open"),
            Event(3, "w-usage", "bigmodel.usage", Severity.Error, "quota"),
        ];

        var rows = TimelineEntries.Board(events, activeSource: QuickPanelFilter.CiSourceKey);

        var row = Assert.Single(rows);
        Assert.Equal("ci ok", row.Summary);
        Assert.Equal("CI", row.Source);
    }

    [Fact]
    public void Board_NullSource_ReturnsAll()
    {
        BoardEvent[] events =
        [
            Event(1, "w-ci", "github.actions.runs", Severity.Success, "ci ok"),
            Event(2, "w-usage", "bigmodel.usage", Severity.Warning, "quota"),
        ];

        Assert.Equal(2, TimelineEntries.Board(events).Count);
    }

    [Fact]
    public void Board_CapsKeepingNewest()
    {
        var events = Enumerable.Range(0, 12)
            .Select(second => Event(second, "w-a", "machine.cpu", Severity.Success, $"e{second}"))
            .ToList();

        var rows = TimelineEntries.Board(events, max: 3);

        Assert.Equal(3, rows.Count);
        Assert.Equal(["e11", "e10", "e9"], rows.Select(row => row.Summary).ToList());
    }

    [Fact]
    public void Board_CarriesTimeSeveritySourceSummaryWidget()
    {
        var at = new DateTimeOffset(2026, 11, 5, 10, 30, 45, TimeSpan.Zero);
        var evt = new BoardEvent(at, State("w-1", "bigmodel.usage", Severity.Error, "quota 95%"), "智谱");

        var row = Assert.Single(TimelineEntries.Board([evt], now: at));

        Assert.Matches(@"^\d{2}:\d{2}:\d{2}$", row.Time);
        Assert.Equal(at.ToLocalTime().ToString("HH:mm:ss"), row.Time);
        Assert.Equal(Severity.Error, row.Severity);
        Assert.Equal(evt.Source, row.Source); // 来源位=事件自带显示名（面板侧 SourceLabel 算好传入，Board 原样透传）
        Assert.Equal("quota 95%", row.Summary);
        Assert.Equal("w-1", row.WidgetId);
        Assert.Same(evt.State, row.State); // 事件时点快照随行（RECENT 单击进 L3 用）
    }

    [Fact]
    public void Board_SameDayEvents_ShowTimeOnly()
    {
        // 方案 A/B 拍板②：同日条目只显时刻（HH:mm:ss）。now 与事件同一时刻——「同日」判定与宿主时区
        // 完全无关（两轮评审修复：固定 UTC 时刻在任意 ±offset 宿主都可能跨午夜，同刻构造是唯一可移植面）
        var at = new DateTimeOffset(2026, 11, 5, 4, 30, 45, TimeSpan.Zero);
        var evt = new BoardEvent(at, State("w-1", "bigmodel.usage", Severity.Error, "quota"), "智谱");

        var row = Assert.Single(TimelineEntries.Board([evt], now: at));

        Assert.Equal(at.ToLocalTime().ToString("HH:mm:ss"), row.Time);
    }

    [Fact]
    public void Board_CrossDayEvents_CarryDate()
    {
        // 方案 A 拍板②：跨日条目带日期（「11-06 07:29」口径）——隔天事件读不出日期的缺陷修复
        var at = new DateTimeOffset(2026, 11, 5, 10, 30, 0, TimeSpan.Zero);
        var evt = new BoardEvent(at, State("w-1", "bigmodel.usage", Severity.Warning, "quota"), "智谱");

        var row = Assert.Single(TimelineEntries.Board([evt], now: at.AddDays(1)));

        Assert.Equal(at.ToLocalTime().ToString("MM-dd HH:mm"), row.Time);
        Assert.Matches(@"^\d{2}-\d{2} \d{2}:\d{2}$", row.Time);
    }

    [Fact]
    public void BoardLimits_AreBoardRelaxed()
    {
        // PANEL-UPGRADE-1：详情时间线 8 → 30，看板主区 50 条滚动承载
        Assert.Equal(30, TimelineEntries.MaxEntries);
        Assert.Equal(50, TimelineEntries.BoardMaxEntries);
    }
}
