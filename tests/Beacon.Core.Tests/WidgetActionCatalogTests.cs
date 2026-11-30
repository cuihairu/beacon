using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>向导步骤③显隐源：组件类型 → 动作能力（WIZARD-3STEP-1）。读数面两步、生命周期/事件流/HTTP 三步。</summary>
public sealed class WidgetActionCatalogTests
{
    [Theory]
    [InlineData("github.actions.runs")]
    [InlineData("github.pull_requests")]
    [InlineData("jenkins.build")]
    [InlineData("herald.incidents")]
    [InlineData("herald.feed")]
    [InlineData("herald.deliveries")]
    [InlineData("http.status")]
    [InlineData("http.quota")]
    public void LifecycleEventAndHttpStatusTypes_HaveActions(string widgetType)
    {
        var capability = WidgetActionCatalog.Of(widgetType);

        Assert.False(capability.IsTwoStep);
        Assert.NotEmpty(capability.Configurable);
        Assert.Equal(widgetType, capability.WidgetType);
    }

    [Theory]
    [InlineData("bigmodel.usage")]
    [InlineData("ark.usage")]
    [InlineData("kimi.usage")]
    [InlineData("moonshot.balance")]
    [InlineData("deepseek.balance")]
    [InlineData("mimo.models")]
    [InlineData("qwen.usage")]
    [InlineData("sensenova.usage")]
    [InlineData("claude.sessions")]
    [InlineData("codex.sessions")]
    [InlineData("copilot.quota")]
    [InlineData("opencode.budget")]
    [InlineData("machine.local")]
    [InlineData("machine.net")]
    public void QuotaBalanceAndLocalStatTypes_AreTwoStep(string widgetType)
    {
        var capability = WidgetActionCatalog.Of(widgetType);

        Assert.True(capability.IsTwoStep);
        Assert.Empty(capability.BuiltIn);
        Assert.Empty(capability.Configurable);
    }

    [Fact]
    public void ActionsRuns_ExposesBuiltInRetryAndCancel()
    {
        var capability = WidgetActionCatalog.Of(WidgetActionCatalog.ActionsRunsType);

        Assert.Equal([WidgetActionCatalog.RetryFailedJobsKey, WidgetActionCatalog.CancelRunKey], capability.BuiltIn);
    }

    [Fact]
    public void BuiltInButtons_OnlyOnActionsRuns()
    {
        Assert.Empty(WidgetActionCatalog.Of("github.pull_requests").BuiltIn);
        Assert.Empty(WidgetActionCatalog.Of("jenkins.build").BuiltIn);
    }

    [Fact]
    public void WorkflowDispatch_OnlyForGitHubTypes()
    {
        Assert.Contains(WidgetActionCatalog.WorkflowDispatchType, WidgetActionCatalog.Of("github.pull_requests").Configurable);
        Assert.DoesNotContain(WidgetActionCatalog.WorkflowDispatchType, WidgetActionCatalog.Of("jenkins.build").Configurable);
        Assert.DoesNotContain(WidgetActionCatalog.WorkflowDispatchType, WidgetActionCatalog.Of("herald.incidents").Configurable);
        Assert.DoesNotContain(WidgetActionCatalog.WorkflowDispatchType, WidgetActionCatalog.Of("http.status").Configurable);
    }

    [Theory]
    [InlineData("github.actions.runs")]
    [InlineData("github.pull_requests")]
    [InlineData("jenkins.build")]
    [InlineData("herald.incidents")]
    [InlineData("http.status")]
    public void EveryActionCapableType_OffersAllGenericExecutors(string widgetType)
    {
        var configurable = WidgetActionCatalog.Of(widgetType).Configurable;

        Assert.Contains("http", configurable);
        Assert.Contains("webhook", configurable);
        Assert.Contains("local.command", configurable);
        Assert.Contains("open.url", configurable);
    }

    [Fact]
    public void TypePrefixMatch_IsOrdinalAndCaseSensitive()
    {
        Assert.False(WidgetActionCatalog.HasActions("GitHub.actions.runs"));
        Assert.False(WidgetActionCatalog.HasActions("githubx.status"));
        Assert.False(WidgetActionCatalog.HasActions(string.Empty));
    }
}
