using System.Text.RegularExpressions;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>批 5b（I18N-SETTINGS-1）：组件类型/字段描述符三前缀（widget.type. 23 / widget.field. 78 /
/// widget.fieldph. 78 = 179 键）双语登记齐全、英文侧不混中文、两侧都不漏键名、槽位双语一致；
/// 23 个真实类型键逐一在册；动态取词（WidgetTypeDisplayName/WidgetFieldLabel/WidgetFieldPlaceholder）
/// 两种语言都解析且未登记键退键本身 / 占位退 null。与 UiStringsTests 同集合串行（语言是静态全局量）。</summary>
[Collection("UiStrings")]
public sealed class UiStringsWidgetDescriptorsTests
{
    /// <summary>批 5b 键前缀全集；增删本批文案落在这三个前缀下即被本门覆盖。</summary>
    private static readonly string[] Prefixes = ["widget.type.", "widget.field.", "widget.fieldph."];

    private static readonly Regex Slot = new(@"\{(\d+)\}", RegexOptions.Compiled);

    /// <summary>23 个真实组件类型 Id（= 各 provider 描述符 Type；Connections.Tests 侧逐描述符钉解析）。</summary>
    internal static readonly string[] TypeIds =
    [
        "ark.usage", "bigmodel.usage", "claude.usage", "codex.usage", "copilot.usage",
        "deepseek.balance", "github.pull_requests", "github.actions.runs", "machine.git",
        "herald.incidents", "herald.feed", "herald.deliveries", "http.status", "http.quota",
        "jenkins.build", "kimi.coding", "machine.net", "machine.local", "mimo.usage",
        "moonshot.balance", "opencode.usage", "qwen.usage", "sensenova.tokenplan",
    ];

    public UiStringsWidgetDescriptorsTests()
    {
        UiStrings.SetLanguage("en"); // 每例归位：静态状态不跨例漂移
    }

    private static string[] BatchKeys()
        => UiStrings.Keys("en").Where(k => Prefixes.Any(p => k.StartsWith(p, StringComparison.Ordinal))).ToArray();

    [Fact]
    public void EveryBatchKeyIsRegisteredInBothLanguages()
    {
        var chinese = UiStrings.Keys("zh");
        var batch = BatchKeys();
        Assert.True(batch.Length >= 179, $"batch 5b expected 179+ keys, got {batch.Length}");
        foreach (var key in batch)
        {
            Assert.Contains(key, chinese);
        }
    }

    [Fact]
    public void EnglishBatchTextCarriesNoChineseAndNeverLeaksKey()
    {
        foreach (var key in BatchKeys())
        {
            var value = UiStrings.Get(key);
            Assert.False(string.IsNullOrWhiteSpace(value), key);
            Assert.False(value.Any(c => c >= 0x4E00 && c <= 0x9FFF), $"{key} = {value}");
            Assert.False(value.StartsWith(key + ".", StringComparison.Ordinal), $"{key} leaked: {value}"); // 缺键退键名 = 未登记
        }
    }

    [Fact]
    public void ChineseBatchTextNeverLeaksKey()
    {
        UiStrings.SetLanguage("zh");
        foreach (var key in BatchKeys())
        {
            var value = UiStrings.Get(key);
            Assert.False(string.IsNullOrWhiteSpace(value), key);
            Assert.False(value.StartsWith(key + ".", StringComparison.Ordinal), $"{key} leaked: {value}");
        }
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void FormatTemplates_KeepSlotsPerLanguage()
    {
        UiStrings.SetLanguage("zh");
        var chinese = BatchKeys().ToDictionary(k => k, k => UiStrings.Get(k));
        UiStrings.SetLanguage("en");
        foreach (var (key, zhText) in chinese)
        {
            var enText = UiStrings.Get(key);
            var enSlots = Slot.Matches(enText).Select(m => m.Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var zhSlots = Slot.Matches(zhText).Select(m => m.Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            Assert.True(enSlots.SequenceEqual(zhSlots), $"{key}: en [{string.Join(",", enSlots)}] vs zh [{string.Join(",", zhSlots)}]");
        }
    }

    [Fact]
    public void AllTwentyThreeRealTypeKeysAreRegistered()
    {
        Assert.Equal(23, TypeIds.Length);
        foreach (var language in new[] { "en", "zh" })
        {
            UiStrings.SetLanguage(language);
            foreach (var type in TypeIds)
            {
                var value = UiStrings.Get($"widget.type.{type}");
                Assert.False(value.StartsWith("widget.type.", StringComparison.Ordinal), $"{language} {type}");
                Assert.False(string.IsNullOrWhiteSpace(value), type);
            }
        }
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void DynamicAccessors_ResolvePerLanguageAndFallBack()
    {
        UiStrings.SetLanguage("en");
        Assert.Equal("Xiaomi MiMo usage (open platform)", UiStrings.WidgetTypeDisplayName("mimo.usage"));
        Assert.Equal("Warning threshold (%)", UiStrings.WidgetFieldLabel("qwen.usage.warn_percent"));
        Assert.Equal("Warning threshold (used %)", UiStrings.WidgetFieldLabel("copilot.usage.warn_percent"));
        Assert.Equal("default 30", UiStrings.WidgetFieldPlaceholder("kimi.coding.warn_percent"));
        Assert.Equal("mystery.type", UiStrings.WidgetTypeDisplayName("mystery.type")); // 未登记类型退 Id 本身
        Assert.Equal("mystery.key", UiStrings.WidgetFieldLabel("mystery.key")); // 未登记键退键本身
        Assert.Null(UiStrings.WidgetFieldPlaceholder("mystery.key")); // 未登记占位退 null（App 侧 ?? 兜底）

        UiStrings.SetLanguage("zh");
        Assert.Equal("小米 MiMo 用量（开放平台）", UiStrings.WidgetTypeDisplayName("mimo.usage"));
        Assert.Equal("告警阈值（%）", UiStrings.WidgetFieldLabel("qwen.usage.warn_percent"));
        Assert.Equal("告警阈值（已用 %）", UiStrings.WidgetFieldLabel("copilot.usage.warn_percent"));
        Assert.Equal("默认 30", UiStrings.WidgetFieldPlaceholder("kimi.coding.warn_percent"));
        Assert.Equal("mystery.type", UiStrings.WidgetTypeDisplayName("mystery.type"));
        Assert.Null(UiStrings.WidgetFieldPlaceholder("mystery.key"));
        UiStrings.SetLanguage("en"); // 收尾复位
    }
}
