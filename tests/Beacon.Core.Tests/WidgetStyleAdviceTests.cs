using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>
/// 样式推荐（SET-UX-05，2026-11-24 原型落地批2）：按类型数据能力给模板候选推荐排序。行为锁：
/// ① 兼容项在前（注册表序），首个兼容项即推荐档（画廊默认选中位同源）；
/// ② 不兼容项殿后但保留（不再静默剔除），带 CanApply 同源原因（随语言）——「为什么没有进度样式」要看得见；
/// ③ 判定与画廊共用 CanApply（能力声明优先，缺声明回退当前值推断旧口径）；
/// ④ 能力摘要（CapabilityNote）按声明能力给一句说明：进度+窗口 / 仅进度 / 仅窗口 /
///    仅金额 / 纯状态 / 未声明六种口吻各一句。
/// I18N-SETTINGS-1 批 5a：原因/摘要/词表全经 UiStrings，本类锁中文态断言（与 UiStrings 同集合串行），
///    Reasons_AndNotes_FollowLanguage 另锁英文态。
/// </summary>
[Collection("UiStrings")]
public sealed class WidgetStyleAdviceTests : IDisposable
{
    public WidgetStyleAdviceTests() => UiStrings.SetLanguage("zh"); // 每例归位：断言锁中文句

    public void Dispose() => UiStrings.SetLanguage("en");

    private static WidgetState State(double? progress) => new()
    {
        WidgetId = "w",
        WidgetType = "t",
        ConnectionId = "c",
        Severity = Severity.Info,
        Lifecycle = LifecycleState.Success,
        Progress = progress,
        Summary = "摘要",
        FetchedAt = DateTimeOffset.UtcNow,
    };

    [Fact]
    public void ProgressType_RecommendsRegistryOrderAndBlocksWindowOnlyTemplates()
    {
        var advice = WidgetStyleAdvice.List(DisplayTemplateKinds.ProgressOnly, State(null));
        Assert.True(advice[0].Recommended);
        Assert.Equal("bar", advice[0].TemplateId); // 注册表序首位=横条=默认档
        Assert.All(advice.Take(5), row => Assert.True(row.Ok)); // bar/ring/number/pool/statusline 全兼容
        Assert.All(advice.Take(5), row => Assert.Null(row.Reason));
        Assert.Equal(7, advice.Count); // + quotaline/metricgrid（SET-UX-07）
        Assert.False(advice[5].Ok); // quotaline 还要窗口能力（进度已具备，缺的只有窗口）
        Assert.Contains("多窗口读数", advice[5].Reason!);
        Assert.False(advice[6].Ok); // metricgrid 只要窗口能力
        Assert.Contains("多窗口读数", advice[6].Reason!);
    }

    [Fact]
    public void StatusType_AppendsBlockedRowsWithReason()
    {
        var advice = WidgetStyleAdvice.List(DisplayTemplateKinds.StatusOnly, State(null));
        var ok = advice.Where(row => row.Ok).ToArray();
        var blocked = advice.Where(row => !row.Ok).ToArray();
        Assert.Single(ok); // 状态行唯一兼容
        Assert.Equal("statusline", ok[0].TemplateId);
        Assert.True(ok[0].Recommended);
        Assert.Equal(6, blocked.Length); // 进度四件+额度多窗殿后（点名无百分比），多指标殿后（点名无多窗口读数）
        Assert.All(blocked, row => Assert.False(row.Recommended));
        Assert.Equal(5, blocked.Count(row => row.Reason!.Contains("百分比"))); // bar/ring/number/pool/quotaline
        var metricgrid = Assert.Single(blocked, row => row.Reason!.Contains("多窗口读数"));
        Assert.Equal("metricgrid", metricgrid.TemplateId);
    }

    [Fact]
    public void AmountType_KeepsReasonVisibleNotSilent()
    {
        var advice = WidgetStyleAdvice.List(DisplayTemplateKinds.AmountOnly, State(0.5));
        // 有当前值也不放行（能力声明优先，「这次有值」≠「支持进度」）；原因点名缺的是百分比
        var blocked = advice.Where(row => !row.Ok).ToArray();
        Assert.Equal(6, blocked.Length);
        Assert.Equal(5, blocked.Count(row => row.Reason!.Contains("百分比")));
        Assert.Single(blocked, row => row.Reason!.Contains("多窗口读数")); // metricgrid
        // 金额类的独有口吻在能力摘要（CapabilityNote）里——见下测试
    }

    [Fact]
    public void WindowsOnlyType_UnlocksMetricGrid()
    {
        // 仅窗口（copilot/本机）：SET-UX-07 percent-of 落地后多指标模板可按 payload 键直读；
        // 进度样式仍锁（state.Progress 无值）。
        var advice = WidgetStyleAdvice.List(DisplayTemplateKinds.WindowsOnly, State(null));
        var ok = advice.Where(row => row.Ok).ToArray();
        Assert.Equal(2, ok.Length);
        Assert.Equal("statusline", ok[0].TemplateId);
        Assert.Equal("metricgrid", ok[1].TemplateId);
        Assert.Equal(5, advice.Count(row => !row.Ok)); // 进度四件+额度多窗
    }

    [Fact]
    public void MissingDeclaration_FallsBackToCurrentValueInference()
    {
        // dataKinds=null 才走旧口径回退：state.Progress 有值 → 进度样式兼容
        var advice = WidgetStyleAdvice.List(null, State(0.52));
        Assert.All(advice, row => Assert.True(row.Ok));
        var adviceEmpty = WidgetStyleAdvice.List(null, null); // 无状态也无声明 → 只剩状态行
        Assert.All(adviceEmpty, row => Assert.Equal(row.TemplateId == "statusline", row.Ok));
        // 空集是「声明了没有任何能力」（不是缺声明）：即使当前值有进度也不放行——声明优先
        var adviceDeclaredNone = WidgetStyleAdvice.List(DisplayTemplateKinds.None, State(0.52));
        Assert.All(adviceDeclaredNone, row => Assert.Equal(row.TemplateId == "statusline", row.Ok));
    }

    [Fact]
    public void CapabilityNote_CoversAllDeclaredShapes()
    {
        Assert.Contains("多窗口", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.ProgressAndWindows));
        Assert.Contains("横条", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.ProgressOnly));
        Assert.Contains("置灰", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.WindowsOnly));
        Assert.Contains("余额金额", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.AmountOnly));
        Assert.Contains("状态行", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.StatusOnly));
        Assert.Contains("置灰", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.None)); // 未声明=通用句
        Assert.Contains("置灰", WidgetStyleAdvice.CapabilityNote(null));
    }

    [Fact]
    public void Describe_CoversFullVocabulary()
    {
        Assert.Equal("百分比", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Progress));
        Assert.Equal("多窗口读数", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Windows));
        Assert.Equal("余额金额", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Amount));
        Assert.Equal("状态读数", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Status));
        Assert.Equal("bogus", DisplayTemplateKinds.Describe("bogus")); // 未认词表回原词
    }

    [Fact]
    public void Reasons_AndNotes_FollowLanguage()
    {
        // 英文态：原因点名缺的能力词、行高预算句、能力摘要与模板名/参数标签全部换词（不漏键名）
        UiStrings.SetLanguage("en");
        var advice = WidgetStyleAdvice.List(DisplayTemplateKinds.ProgressOnly, State(null), "row");
        Assert.Contains("exceeds the board status-row budget", advice[5].Reason!);
        var status = WidgetStyleAdvice.List(DisplayTemplateKinds.StatusOnly, State(null));
        Assert.Contains("no percentage data", status.First(row => !row.Ok).Reason!);
        Assert.Equal("percentage", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Progress));
        Assert.Equal("multi-window readings", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Windows));
        Assert.Contains("greyed out", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.WindowsOnly));
        Assert.Contains("status line is the default", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.StatusOnly));
        var bar = DisplayTemplates.All.First(t => t.Id == "bar");
        Assert.Equal("Bar", bar.Name);
        Assert.Equal("Bar width", bar.Parameters["width"].Label);
        Assert.Equal("bar.width", bar.Parameters["width"].LabelKey);
        Assert.Equal("nolabel", new TemplateParameter("k", "nolabel", "text", "d").Label); // 未登记键退键本身
        UiStrings.SetLanguage("zh");
        Assert.Equal("横条", bar.Name);
        Assert.Equal("条宽", bar.Parameters["width"].Label);
    }

    // —— SET-UX-ROW-2：切应用位置=清单跟着变（用户报「有些根本不是对应显示方式选项」）——

    [Fact]
    public void RowSurface_BlocksTallTemplatesWithReason()
    {
        // 看板状态行=单行紧凑带：行高预算 40 DIP，超预算模板置灰带原因（不再静默剔除）。
        // 口径含 CI 实证——AE3/SF3 在 row 面套圆环(34)并断言落盘，故 34 级单行族不得被挡。
        var advice = WidgetStyleAdvice.List(DisplayTemplateKinds.ProgressOnly, State(null), "row");
        var ok = advice.Where(row => row.Ok).ToArray();
        Assert.Equal(4, ok.Length); // 单行族全在：横条(32)/圆环(34)/水位(34)/状态行(32)
        Assert.Equal("bar", ok[0].TemplateId);
        Assert.True(ok[0].Recommended); // 推荐档仍取注册表序首位兼容项
        Assert.Equal("statusline", ok[3].TemplateId);
        var blocked = advice.Where(row => !row.Ok).ToArray();
        Assert.Equal(3, blocked.Length);
        Assert.All(blocked, row => Assert.Contains("超看板状态行预算", row.Reason!)); // 数字卡/额度多窗/多指标
    }

    [Fact]
    public void TileSurface_KeepsTallTemplatesCompatible()
    {
        // 桌面 tile 面不受紧凑行预算约束：同一组件切回桌面，被行高预算挡住的三件恢复可用
        var advice = WidgetStyleAdvice.List(DisplayTemplateKinds.ProgressOnly, State(null), "tile");
        Assert.All(advice.Take(5), row => Assert.True(row.Ok));
        Assert.DoesNotContain(advice, row => row.Reason is { } reason && reason.Contains("超看板状态行预算"));
    }

    [Fact]
    public void DetailSurface_HasNoRowHeightBudget()
    {
        // 详情面=全尺寸呈现，行高预算不适用；口径与 tile 同（仅能力维度）
        var detail = WidgetStyleAdvice.List(DisplayTemplateKinds.ProgressOnly, State(null), "detail");
        Assert.Equal(5, detail.Count(row => row.Ok));
        Assert.DoesNotContain(detail, row => row.Reason is { } reason && reason.Contains("超看板状态行预算"));
    }
}
