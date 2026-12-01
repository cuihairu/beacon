using System.Text.RegularExpressions;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>设置页正文迁移批 4（I18N-SETTINGS-1）：常规/桌面显示/外观/组件中心/组件树/导入导出页 + Core
/// 刷新档位（PollIntervalOptions/RefreshIntervalResolver）/去向（ComponentPlacement）/目录（ComponentCenterCatalog）
/// 全经 UiStrings 取词——六个前缀键双语登记齐全、英文侧不混中文、模板槽位双语一致、反馈句守 ✓/✗ 前缀、
/// 状态短句封闭词表与类别名按语言解析。与 UiStringsTests 同集合串行（语言是静态全局量）。</summary>
[Collection("UiStrings")]
public sealed class UiStringsSettingsPagesTextTests
{
    /// <summary>批 4 键前缀全集；增删页面文案落在这六个前缀下即被本门覆盖。</summary>
    private static readonly string[] Prefixes = ["page.", "poll.", "period.", "refresh.", "placement.", "catalog."];

    /// <summary>反馈句（控件旁反馈面，Feedback(target, message, error) 以 ✗ 前缀=失败口径显示红色）——
    /// 必须守 ✓/✗ 前缀约定，与 widget.feedback.*/provider.* 既有键同款。</summary>
    private static readonly Regex FeedbackKey =
        new(@"^page\.(hotkey\.(ok|failed)|io\.(exported|exportFailed|imported|importFailed)|theme\.(colorInvalid|colorSaved|resetDone)|tree\.fb\.(?!customTree\b))", RegexOptions.Compiled); // customTree 是样式名（画廊继承态行），不是反馈句

    private static readonly Regex Slot = new(@"\{(\d+)\}", RegexOptions.Compiled);

    public UiStringsSettingsPagesTextTests()
    {
        UiStrings.SetLanguage("en"); // 每例归位：静态状态不跨例漂移
    }

    private static string[] BatchKeys()
        => UiStrings.Keys("en").Where(k => Prefixes.Any(p => k.StartsWith(p, StringComparison.Ordinal))).ToArray();

    [Fact]
    public void EveryBatchKeyIsRegisteredInBothLanguages()
    {
        var english = UiStrings.Keys("en");
        var chinese = UiStrings.Keys("zh");
        var batch = BatchKeys();
        Assert.True(batch.Length >= 200, $"batch 4 expected 200+ keys, got {batch.Length}");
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
            Assert.False(value.StartsWith(key + "."), $"{key} leaked: {value}"); // 缺键退键名（Get 兜底）= 未登记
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
    public void FeedbackTemplates_KeepCheckPrefixPerLanguage()
    {
        foreach (var key in BatchKeys().Where(k => FeedbackKey.IsMatch(k)))
        {
            var en = UiStrings.Get(key);
            Assert.True(en.StartsWith("✓ ") || en.StartsWith("✗ "), $"{key} en = {en}");
            UiStrings.SetLanguage("zh");
            var zh = UiStrings.Get(key);
            UiStrings.SetLanguage("en");
            Assert.True(zh.StartsWith("✓") || zh.StartsWith("✗"), $"{key} zh = {zh}");
            // 失败/成功语义双语同向（✗ 对 ✗、✓ 对 ✓）
            Assert.Equal(en[0], zh[0]);
        }
    }

    [Fact]
    public void PageTemplates_ResolvePerLanguage()
    {
        Assert.Equal("Status monitoring (3)", UiStrings.PageCenterGroupCount("Status monitoring", 3));
        Assert.Equal("Every 2 min · this component's refresh rate", UiStrings.RefreshDescribeComponent("2 min"));
        Assert.Equal("Shown (own window)", UiStrings.PlacementNoteShownFloating);
        Assert.Equal("Island slot 5 does not fit the collapsed row (reachable in carousel mode)", UiStrings.PlacementNoteOverflows(5));
        Assert.Equal("✓ Exported to C:\\beacon.json (no secrets; the importer must re-enter them).", UiStrings.PageIoExported("C:\\beacon.json"));
        Assert.Equal("✓ Imported 2 connections / 3 widgets / 1 pins / 0 actions; please re-enter the keys in Connections: a, b.", UiStrings.PageIoImported(2, 3, 1, 0, UiStrings.PageIoImportReentry("a, b")));
        Assert.Equal("✗ Hotkey Ctrl+Alt+Z failed to register (taken by another program or invalid); the previous hotkey Ctrl+Alt+B is still active — change it in the box above and try again.", UiStrings.PageHotkeyFailed("Ctrl+Alt+Z", "Ctrl+Alt+B"));
        Assert.Equal("Info (blank = default #FF6A6A6A)", UiStrings.PageThemeColorHeader("Info", "#FF6A6A6A"));
        Assert.Equal("✓ Display style applied to bigmodel.usage:GLM on the tile surface (other surfaces kept, re-rendered immediately); advanced combinations can still use the \"Component tree\" editor.", UiStrings.PageTreeFeedbackAppliedDirect("bigmodel.usage:GLM", "tile"));
        Assert.Equal("Floating island", UiStrings.CatalogCategoryName(ComponentCenterCatalog.CategoryIsland));
        Assert.Equal("Progress ring", UiStrings.CatalogIslandRing);
        Assert.Equal("General", UiStrings.PageGeneralTitle);
        Assert.Equal("Desktop display", UiStrings.PageDesktopTitle);
        Assert.Equal("Appearance", UiStrings.PageAppearanceTitle);
        Assert.Equal("Component Center", UiStrings.PageCenterTitle);
        UiStrings.SetLanguage("zh");
        Assert.Equal("状态监控（3）", UiStrings.PageCenterGroupCount("状态监控", 3));
        Assert.Equal("每 2 分钟 · 此组件刷新频率", UiStrings.RefreshDescribeComponent("2 分钟"));
        Assert.Equal("已显示（独立窗口）", UiStrings.PlacementNoteShownFloating);
        Assert.Equal("上岛序第 5 位，收起行放不下（轮播档可轮到）", UiStrings.PlacementNoteOverflows(5));
        Assert.Equal("✓ 已导出到 C:\\beacon.json（不含密钥；导入方需重录）。", UiStrings.PageIoExported("C:\\beacon.json"));
        Assert.Equal("✓ 已导入 2 连接 / 3 组件 / 1 钉选 / 0 动作；请在「连接」里重录密钥：a、b。", UiStrings.PageIoImported(2, 3, 1, 0, UiStrings.PageIoImportReentry("a、b")));
        Assert.Equal("✗ 热键 Ctrl+Alt+Z 注册失败（被其他程序占用或格式无效），原热键 Ctrl+Alt+B 仍生效——请在上方框更换后重试。", UiStrings.PageHotkeyFailed("Ctrl+Alt+Z", "Ctrl+Alt+B"));
        Assert.Equal("信息（留空 = 默认 #FF6A6A6A）", UiStrings.PageThemeColorHeader("信息", "#FF6A6A6A"));
        Assert.Equal("✓ 已应用展示样式到 bigmodel.usage:GLM 的 tile 面（其余面保留，即时重渲）；高级组合仍可走「组件树」编辑器。", UiStrings.PageTreeFeedbackAppliedDirect("bigmodel.usage:GLM", "tile"));
        Assert.Equal("悬浮岛", UiStrings.CatalogCategoryName(ComponentCenterCatalog.CategoryIsland));
        Assert.Equal("进度环", UiStrings.CatalogIslandRing);
        Assert.Equal("常规", UiStrings.PageGeneralTitle);
        Assert.Equal("桌面显示", UiStrings.PageDesktopTitle);
        Assert.Equal("外观", UiStrings.PageAppearanceTitle);
        Assert.Equal("组件中心", UiStrings.PageCenterTitle);
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void DynamicKeys_FallBackWithoutLeakingKeyName()
    {
        Assert.Equal("bogus", UiStrings.CatalogCategoryName("bogus"));
        Assert.Equal("Unknown", UiStrings.PlacementDesktopLabel("bogus"));
        Assert.Equal("Unknown", UiStrings.PlacementIslandLabel("bogus"));
        UiStrings.SetLanguage("zh");
        Assert.Equal("bogus", UiStrings.CatalogCategoryName("bogus"));
        Assert.Equal("未知", UiStrings.PlacementDesktopLabel("bogus"));
        UiStrings.SetLanguage("en"); // 收尾复位
    }
}
