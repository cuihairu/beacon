using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Connections.Tests;

/// <summary>
/// 批 5b（I18N-SETTINGS-1）：全部 23 个 provider 描述符的显示文本经 UiStrings 随语言解析——
/// 类型 DisplayName / 字段标签 / 占位在 zh/en 两语言下都取到登记词且不漏键名；
/// 稳定键契约（LabelKey="{type}.{key}"、PlaceholderKey="{type}.{key}.ph"）不随语言变，
/// 记录身份（Type/Key/LabelKey）与显示文本分离（与 DisplayTemplates 同款设计）。
/// </summary>
[Collection("UiStrings")]
public sealed class WidgetDescriptorTextTests : IDisposable
{
    public WidgetDescriptorTextTests() => UiStrings.SetLanguage("en"); // 每例归位：静态语言不跨例漂移
    public void Dispose() => UiStrings.SetLanguage("en");

    private static WidgetTypeDescriptor[] All() =>
    [
        ArkWidgetDescriptors.Usage,
        BigModelWidgetDescriptors.Usage,
        ClaudeWidgetDescriptors.Usage,
        CodexWidgetDescriptors.Usage,
        CopilotWidgetDescriptors.Usage,
        DeepSeekWidgetDescriptors.Balance,
        GitHubWidgetDescriptors.PullRequests,
        GitHubWidgetDescriptors.ActionsRuns,
        GitWorkspaceDescriptors.Git,
        HeraldWidgetDescriptors.Incidents,
        HeraldWidgetDescriptors.Feed,
        HeraldWidgetDescriptors.Deliveries,
        HttpWidgetDescriptors.Status,
        HttpWidgetDescriptors.Quota,
        JenkinsWidgetDescriptors.Build,
        KimiWidgetDescriptors.Coding,
        MachineWidgetDescriptors.Net,
        MachineWidgetDescriptors.Local,
        MiMoWidgetDescriptors.Usage,
        MoonshotWidgetDescriptors.Balance,
        OpenCodeWidgetDescriptors.Usage,
        QwenWidgetDescriptors.Usage,
        SenseNovaWidgetDescriptors.Usage,
    ];

    [Fact]
    public void DisplayNames_ResolvePerLanguageWithoutKeyLeak()
    {
        Assert.Equal(23, All().Length);
        foreach (var language in new[] { "en", "zh" })
        {
            UiStrings.SetLanguage(language);
            foreach (var descriptor in All())
            {
                Assert.False(string.IsNullOrWhiteSpace(descriptor.DisplayName), $"{language} {descriptor.Type}");
                Assert.False(
                    descriptor.DisplayName.StartsWith("widget.type.", StringComparison.Ordinal),
                    $"{language} {descriptor.Type} leaked: {descriptor.DisplayName}");
                Assert.Equal(UiStrings.WidgetTypeDisplayName(descriptor.Type), descriptor.DisplayName);
            }
        }
        // 双语逐名钉（抽样三态：本机/品牌/长句）
        UiStrings.SetLanguage("en");
        Assert.Equal("Xiaomi MiMo usage (open platform)", MiMoWidgetDescriptors.Usage.DisplayName);
        Assert.Equal("GitHub Actions Runs", GitHubWidgetDescriptors.ActionsRuns.DisplayName);
        Assert.Equal("This PC resources (CPU · memory · disk)", MachineWidgetDescriptors.Local.DisplayName);
        UiStrings.SetLanguage("zh");
        Assert.Equal("小米 MiMo 用量（开放平台）", MiMoWidgetDescriptors.Usage.DisplayName);
        Assert.Equal("GitHub Actions Runs", GitHubWidgetDescriptors.ActionsRuns.DisplayName);
        Assert.Equal("本机资源（CPU · 内存 · 磁盘）", MachineWidgetDescriptors.Local.DisplayName);
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void FieldLabelsAndPlaceholders_ResolvePerLanguageWithoutKeyLeak()
    {
        var fieldCount = 0;
        foreach (var language in new[] { "en", "zh" })
        {
            UiStrings.SetLanguage(language);
            foreach (var descriptor in All())
            {
                foreach (var field in descriptor.Fields)
                {
                    fieldCount++;
                    Assert.False(string.IsNullOrWhiteSpace(field.DisplayName), $"{language} {descriptor.Type}.{field.Key}");
                    Assert.False(field.DisplayName.StartsWith("widget.field.", StringComparison.Ordinal),
                        $"{language} {descriptor.Type}.{field.Key} leaked: {field.DisplayName}");
                    Assert.Equal(UiStrings.WidgetFieldLabel(field.LabelKey), field.DisplayName);
                    if (field.PlaceholderKey is null)
                    {
                        Assert.Null(field.Placeholder);
                    }
                    else
                    {
                        Assert.False(string.IsNullOrWhiteSpace(field.Placeholder), $"{language} {descriptor.Type}.{field.Key} ph");
                        Assert.False(field.Placeholder!.StartsWith("widget.fieldph.", StringComparison.Ordinal),
                            $"{language} {descriptor.Type}.{field.Key} ph leaked: {field.Placeholder}");
                    }
                }
            }
        }
        Assert.Equal(156, fieldCount); // 78 字段 × 2 语言
    }

    [Fact]
    public void StableKeys_FollowTypeAndFieldContract()
    {
        // 键 = 稳定身份：语言切换前后 Key/LabelKey/PlaceholderKey 逐字段不变
        UiStrings.SetLanguage("zh");
        var zhKeys = All().SelectMany(d => d.Fields.Select(f => (d.Type, f.Key, f.LabelKey, f.PlaceholderKey))).ToArray();
        UiStrings.SetLanguage("en");
        var enKeys = All().SelectMany(d => d.Fields.Select(f => (d.Type, f.Key, f.LabelKey, f.PlaceholderKey))).ToArray();
        Assert.Equal(zhKeys, enKeys);
        foreach (var (type, key, labelKey, placeholderKey) in enKeys)
        {
            Assert.Equal($"{type}.{key}", labelKey);
            Assert.Equal($"{type}.{key}", placeholderKey); // 前缀 widget.fieldph. 即占位命名空间（键不带后缀，批 5a 同款）
        }
    }
}
