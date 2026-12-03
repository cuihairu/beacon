using Beacon.Core.Services;

namespace Beacon.Connections.Tests;

/// <summary>
/// P1-4 一致性钉板：Core 侧 ProviderCapabilities 的稳定键映射（Core 不引用 Connections）
/// 必须与 Connections 真实描述符对齐——类型全集、规范类型的 DataKinds、前缀覆盖。
/// 与既有 WidgetCapabilityTests 同源，防止能力声明与描述符各自漂移。
/// </summary>
public sealed class ProviderCapabilityConsistencyTests
{
    private static readonly (string Type, IReadOnlySet<string> DataKinds)[] Descriptors =
    [
        (GitHubWidgetDescriptors.PullRequests.Type, GitHubWidgetDescriptors.PullRequests.DataKinds),
        (GitHubWidgetDescriptors.ActionsRuns.Type, GitHubWidgetDescriptors.ActionsRuns.DataKinds),
        (JenkinsWidgetDescriptors.Build.Type, JenkinsWidgetDescriptors.Build.DataKinds),
        (HeraldWidgetDescriptors.Incidents.Type, HeraldWidgetDescriptors.Incidents.DataKinds),
        (HeraldWidgetDescriptors.Feed.Type, HeraldWidgetDescriptors.Feed.DataKinds),
        (HeraldWidgetDescriptors.Deliveries.Type, HeraldWidgetDescriptors.Deliveries.DataKinds),
        (HttpWidgetDescriptors.Status.Type, HttpWidgetDescriptors.Status.DataKinds),
        (HttpWidgetDescriptors.Quota.Type, HttpWidgetDescriptors.Quota.DataKinds),
        (MachineWidgetDescriptors.Local.Type, MachineWidgetDescriptors.Local.DataKinds),
        (MachineWidgetDescriptors.Net.Type, MachineWidgetDescriptors.Net.DataKinds),
        (GitWorkspaceDescriptors.Git.Type, GitWorkspaceDescriptors.Git.DataKinds),
        (ClaudeWidgetDescriptors.Usage.Type, ClaudeWidgetDescriptors.Usage.DataKinds),
        (CodexWidgetDescriptors.Usage.Type, CodexWidgetDescriptors.Usage.DataKinds),
        (ArkWidgetDescriptors.Usage.Type, ArkWidgetDescriptors.Usage.DataKinds),
        (BigModelWidgetDescriptors.Usage.Type, BigModelWidgetDescriptors.Usage.DataKinds),
        (KimiWidgetDescriptors.Coding.Type, KimiWidgetDescriptors.Coding.DataKinds),
        (MoonshotWidgetDescriptors.Balance.Type, MoonshotWidgetDescriptors.Balance.DataKinds),
        (DeepSeekWidgetDescriptors.Balance.Type, DeepSeekWidgetDescriptors.Balance.DataKinds),
        (MiMoWidgetDescriptors.Usage.Type, MiMoWidgetDescriptors.Usage.DataKinds),
        (QwenWidgetDescriptors.Usage.Type, QwenWidgetDescriptors.Usage.DataKinds),
        (SenseNovaWidgetDescriptors.Usage.Type, SenseNovaWidgetDescriptors.Usage.DataKinds),
        (CopilotWidgetDescriptors.Usage.Type, CopilotWidgetDescriptors.Usage.DataKinds),
        (OpenCodeWidgetDescriptors.Usage.Type, OpenCodeWidgetDescriptors.Usage.DataKinds),
    ];

    [Fact]
    public void EveryDescriptorType_IsRegisteredInCapabilityCatalog()
    {
        foreach (var (type, _) in Descriptors)
        {
            Assert.NotNull(ProviderCapabilities.Find(type));
        }
    }

    [Fact]
    public void CanonicalTypes_DataKindsMatchDescriptors()
    {
        foreach (var capability in ProviderCapabilities.All)
        {
            var descriptor = Assert.Single(Descriptors, d => d.Type == capability.Type);
            Assert.True(capability.DataKinds.SetEquals(descriptor.DataKinds), capability.Type);
        }
    }

    [Fact]
    public void EveryCapabilityPrefix_HasAtLeastOneDescriptor()
    {
        foreach (var capability in ProviderCapabilities.All)
        {
            Assert.Contains(Descriptors,
                d => d.Type.StartsWith(capability.Prefix + ".", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// 别名钉板：Find(alias) 必须自报别名自身 Type，且 DataKinds 与真实描述符一致。
    /// 历史 bug——http.quota/machine.net/machine.git 曾盲目共用规范 provider 的 capability，
    /// 导致自报 Type=http.status/machine.local 且 DataKinds 漂移。CanonicalTypes 测试只遍历
    /// Providers（规范类型），覆盖不到别名，故单列此测试。
    /// </summary>
    [Fact]
    public void AliasTypes_ReportOwnTypeAndMatchDescriptorDataKinds()
    {
        var aliases = new[]
        {
            GitHubWidgetDescriptors.PullRequests.Type,
            HeraldWidgetDescriptors.Feed.Type,
            HeraldWidgetDescriptors.Deliveries.Type,
            HttpWidgetDescriptors.Quota.Type,
            MachineWidgetDescriptors.Net.Type,
            GitWorkspaceDescriptors.Git.Type,
        };

        foreach (var alias in aliases)
        {
            var capability = ProviderCapabilities.Find(alias)!;
            Assert.NotNull(capability);
            Assert.Equal(alias, capability.Type); // 自报类型必须是别名自身，不是规范类型
            var descriptor = Assert.Single(Descriptors, d => d.Type == alias);
            Assert.True(capability.DataKinds.SetEquals(descriptor.DataKinds), alias);
        }
    }
}
