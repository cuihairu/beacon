using System.Text.RegularExpressions;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>批 5a（I18N-SETTINGS-1）：组件中心窗 / 展示模板 / 样式推荐 / 类型短名 / 详情窗 / 渲染诊断 /
/// tile 首态与迁移提示 / GitHub Device Flow 失败句 / 托盘气泡——九个前缀键双语登记齐全、英文侧不混中文、
/// 模板槽位双语一致、反馈句守 ✗ 前缀、渲染诊断守 ⚠ 前缀；动态键（模板 Id / 参数键 / 类型前缀）在
/// 两种语言下都能解析且不漏键名。与 UiStringsTests 同集合串行（语言是静态全局量）。</summary>
[Collection("UiStrings")]
public sealed class UiStringsGalleryTextTests
{
    /// <summary>批 5a 键前缀全集；增删本批文案落在这九个前缀下即被本门覆盖。</summary>
    private static readonly string[] Prefixes =
        ["gallery.", "display.", "advice.", "type.short.", "detail.", "render.", "tile.", "conn.flow.", "app.balloon."];

    private static readonly Regex Slot = new(@"\{(\d+)\}", RegexOptions.Compiled);

    public UiStringsGalleryTextTests()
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
        Assert.True(batch.Length >= 160, $"batch 5a expected 160+ keys, got {batch.Length}");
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
    public void FeedbackAndDiagnosticTemplates_KeepPrefixPerLanguage()
    {
        foreach (var key in BatchKeys())
        {
            foreach (var language in new[] { "en", "zh" })
            {
                UiStrings.SetLanguage(language);
                var text = UiStrings.Get(key);
                if (key.StartsWith("gallery.fb.", StringComparison.Ordinal))
                {
                    Assert.StartsWith("✗ ", text); // 反馈句 ✗ 前缀=失败口径（Feedback(target, message, error) 约定）
                }
                if (key.StartsWith("render.", StringComparison.Ordinal) && !key.EndsWith(".waiting", StringComparison.Ordinal))
                {
                    Assert.StartsWith("⚠ ", text); // 渲染诊断统一 ⚠ 前缀（缺源/未注册/渲染失败/动作不可用）
                }
            }
        }
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void GalleryCatalog_CoversTwelveTypesAndEveryPropLabelInBothLanguages()
    {
        string[] types = ["text", "sectionlabel", "metric", "keyvalue", "progress", "statusdot", "badge", "divider", "actionbutton", "row", "column", "card"];
        string[] props =
        [
            "text", "label", "value", "plainValue", "unit", "fontSize", "tone", "progress", "width", "severity", "size",
            "buttonText", "actionId", "gap", "padding", "when",
        ];
        string[] opts = ["body", "caption", "default", "info", "ok", "warn", "bad", "success", "error", "critical", "sm", "md", "lg"];
        string[] surfaces = ["tile", "row", "detail"];
        foreach (var language in new[] { "en", "zh" })
        {
            UiStrings.SetLanguage(language);
            foreach (var type in types)
            {
                Assert.Equal(UiStrings.Get($"gallery.kind.{type}.name"), UiStrings.GalleryKindName(type));
                Assert.Equal(UiStrings.Get($"gallery.kind.{type}.desc"), UiStrings.GalleryKindDesc(type));
                Assert.DoesNotContain("gallery.kind.", UiStrings.GalleryKindName(type), StringComparison.Ordinal);
            }
            foreach (var prop in props)
            {
                Assert.False(UiStrings.Get($"gallery.prop.{prop}").StartsWith("gallery.prop.", StringComparison.Ordinal), prop);
            }
            foreach (var opt in opts)
            {
                Assert.False(UiStrings.Get($"gallery.opt.{opt}").StartsWith("gallery.opt.", StringComparison.Ordinal), opt);
            }
            foreach (var surface in surfaces)
            {
                Assert.False(UiStrings.Get($"gallery.surface.{surface}").StartsWith("gallery.surface.", StringComparison.Ordinal), surface);
                Assert.False(UiStrings.Get($"gallery.surface.option.{surface}").StartsWith("gallery.surface.", StringComparison.Ordinal), surface);
            }
        }
        Assert.Equal("bogus", UiStrings.GalleryKindName("bogus")); // 未登记键退类型键本身
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void DisplayTemplates_ResolveNameDescAndParamLabelsInBothLanguages()
    {
        foreach (var language in new[] { "en", "zh" })
        {
            UiStrings.SetLanguage(language);
            foreach (var template in DisplayTemplates.All)
            {
                Assert.Equal(UiStrings.Get($"display.template.{template.Id}.name"), template.Name);
                Assert.Equal(UiStrings.Get($"display.template.{template.Id}.desc"), template.Desc);
                foreach (var (key, parameter) in template.Parameters)
                {
                    Assert.Equal(key, parameter.Key);
                    Assert.False(parameter.Label.StartsWith("display.param.", StringComparison.Ordinal), $"{template.Id}.{key}");
                    Assert.Equal(UiStrings.Get($"display.param.{parameter.LabelKey}"), parameter.Label);
                }
            }
            foreach (var kind in new[] { DisplayTemplateKinds.Progress, DisplayTemplateKinds.Windows, DisplayTemplateKinds.Amount, DisplayTemplateKinds.Status })
            {
                Assert.Equal(UiStrings.Get($"display.kind.{kind}"), DisplayTemplateKinds.Describe(kind));
            }
        }
        // 兼容性原因三句都带槽位且双语槽位一致（CanApply 返回给画廊置灰行直显）
        var surface = DisplayTemplates.CanApply(DisplayTemplates.All[0], DisplayTemplateKinds.ProgressOnly, "bogus", null);
        Assert.False(surface.Ok);
        Assert.Contains("bogus", surface.Reason);
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void DynamicKeys_FallBackWithoutLeakingKeyName()
    {
        Assert.Equal("bogus", UiStrings.DisplayTemplateName("bogus"));
        Assert.Equal("bogus", UiStrings.DisplayTemplateDesc("bogus"));
        Assert.Equal("nolabel", UiStrings.DisplayParamLabel("nolabel"));
        Assert.Equal("bogus", UiStrings.DisplayKindName("bogus"));
        Assert.Equal("bogus", UiStrings.TypeShortName("bogus"));
        UiStrings.SetLanguage("zh");
        Assert.Equal("bogus", UiStrings.DisplayTemplateName("bogus"));
        Assert.Equal("nolabel", UiStrings.DisplayParamLabel("nolabel"));
        Assert.Equal("智谱", UiStrings.TypeShortName("bigmodel"));
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void PageTemplates_ResolvePerLanguage()
    {
        Assert.Equal("Beacon · Component Center", UiStrings.GalleryWindowTitle);
        Assert.Equal("Bar · Recommended", UiStrings.GalleryStyleRecommended("Bar"));
        Assert.Equal("Unavailable: This component has no multi-window readings data (no false definite progress)", UiStrings.GalleryStyleUnavailable(UiStrings.DisplayCompatMissingKind(UiStrings.DisplayKindName(DisplayTemplateKinds.Windows))));
        Assert.Equal("Apply to Board status row", UiStrings.GalleryApplyTo(UiStrings.GallerySurfaceRow));
        Assert.Equal("Set separately here · Custom tree", UiStrings.GalleryInheritSet("Custom tree"));
        Assert.Equal("Parameters · Text (text)", UiStrings.GalleryFormParamHeader("Text", "text"));
        Assert.Equal("JSON (tile surface)", UiStrings.GalleryJsonHeader("tile"));
        Assert.Equal("Re-run the failed jobs of run 12345 in cuihairu/beacon?", UiStrings.DetailConfirmRerun("12345", "cuihairu/beacon"));
        Assert.Equal("✗ This window is not connected to the settings page (open it from a component row's \"Display style\").", UiStrings.GalleryFeedbackNotWiredTargeted);
        Assert.Equal("⚠ Missing data source: cpu (machine.cpu)", UiStrings.RenderMissingSource("cpu", "machine.cpu"));
        Assert.Equal("Hotkey Ctrl+Alt+Z failed to register (it may be taken); the previous hotkey Ctrl+Alt+B is still active — change it in settings.", UiStrings.AppBalloonHotkeyFallback("Ctrl+Alt+Z", "Ctrl+Alt+B"));
        Assert.Equal("3 config files failed to read (.bak recovery was attempted, damaged originals kept as *.corrupt) — see the log for details.", UiStrings.AppBalloonConfigFailed(3));
        Assert.Equal("Zhipu", WidgetTypeNames.Of("bigmodel.usage"));
        Assert.Equal("This PC", WidgetTypeNames.Of("machine.cpu"));
        Assert.Equal("This component produces percentages — the bar is the default; ring / number card / pool work as well.", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.ProgressOnly));
        UiStrings.SetLanguage("zh");
        Assert.Equal("Beacon · 组件中心", UiStrings.GalleryWindowTitle);
        Assert.Equal("横条 · 推荐", UiStrings.GalleryStyleRecommended("横条"));
        Assert.Equal("不可用：该组件无多窗口读数数据（不给虚假的确定进度）", UiStrings.GalleryStyleUnavailable(UiStrings.DisplayCompatMissingKind(UiStrings.DisplayKindName(DisplayTemplateKinds.Windows))));
        Assert.Equal("应用到看板状态行", UiStrings.GalleryApplyTo(UiStrings.GallerySurfaceRow));
        Assert.Equal("此处已单独设置 · 自定义树", UiStrings.GalleryInheritSet("自定义树"));
        Assert.Equal("参数 · 文本（text）", UiStrings.GalleryFormParamHeader("文本", "text"));
        Assert.Equal("JSON（tile 面）", UiStrings.GalleryJsonHeader("tile"));
        Assert.Equal("重跑 cuihairu/beacon 的 run 12345 失败 job？", UiStrings.DetailConfirmRerun("12345", "cuihairu/beacon"));
        Assert.Equal("✗ 本窗未接入设置页（请从组件行「展示样式」进入）。", UiStrings.GalleryFeedbackNotWiredTargeted);
        Assert.Equal("⚠ 缺少数据源：cpu（machine.cpu）", UiStrings.RenderMissingSource("cpu", "machine.cpu"));
        Assert.Equal("热键 Ctrl+Alt+Z 注册失败（可能被占用），原热键 Ctrl+Alt+B 仍生效，可在设置中更换。", UiStrings.AppBalloonHotkeyFallback("Ctrl+Alt+Z", "Ctrl+Alt+B"));
        Assert.Equal("有 3 个配置文件读取失败（已尝试 .bak 备份恢复，损坏原件留档 *.corrupt），详见日志。", UiStrings.AppBalloonConfigFailed(3));
        Assert.Equal("智谱", WidgetTypeNames.Of("bigmodel.usage"));
        Assert.Equal("本机", WidgetTypeNames.Of("machine.cpu"));
        Assert.Equal("该组件产百分比——横条为默认档，圆环/数字卡/水位同样可用。", WidgetStyleAdvice.CapabilityNote(DisplayTemplateKinds.ProgressOnly));
        UiStrings.SetLanguage("en"); // 收尾复位
    }
}
