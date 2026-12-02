using System.Text.RegularExpressions;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>批 2b-1（I18N-SETTINGS-1）：连接异常文案前缀（conn.err. / svg.err. / tmpl.err. /
/// widget.fetch.failed）双语登记齐全、英文侧不混中文、两侧都不漏键名、槽位双语一致。
/// 与 UiStringsTests 同集合串行（语言是静态全局量）。</summary>
[Collection("UiStrings")]
public sealed class UiStringsConnectionErrorTextTests
{
    /// <summary>批 2b-1 键前缀全集；新增异常文案落在这四个前缀下即被本门覆盖。</summary>
    private static readonly string[] Prefixes = ["conn.err.", "svg.err.", "tmpl.err.", "widget.fetch.failed"];

    private static readonly Regex Slot = new(@"\{(\d+)\}", RegexOptions.Compiled);

    public UiStringsConnectionErrorTextTests()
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
        Assert.True(batch.Length >= 125, $"batch 2b-1 expected 125+ keys, got {batch.Length}");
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
}
