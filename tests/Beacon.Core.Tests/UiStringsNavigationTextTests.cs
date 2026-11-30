using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>设置页导航壳迁移批 3（I18N-SETTINGS-1）：窗口标题/左栏计数头/搜索框/分组头/读屏名/模块名与副标题
/// 全经 UiStrings 取词——23 个模块键双语登记齐全、英文侧不混中文、未登记键不露键名、计数头模板槽位双语保留。
/// 与 UiStringsTests 同集合串行（语言是静态全局量）。</summary>
[Collection("UiStrings")]
public sealed class UiStringsNavigationTextTests
{
    /// <summary>SettingsWindow.BuildRoot 的模块键全集（左栏 23 行）；增删模块必须同步此表与 nav.module.* 键。</summary>
    private static readonly string[] ModuleKeys =
    [
        "general", "desktop", "appearance", "components", "github", "jenkins", "machine", "herald", "bigmodel", "ark",
        "claude", "kimi", "moonshot", "deepseek", "mimo", "codex", "copilot", "opencode", "qwen", "sensenova", "http",
        "actions", "advanced",
    ];

    public UiStringsNavigationTextTests()
    {
        UiStrings.SetLanguage("en"); // 每例归位：静态状态不跨例漂移
    }

    [Fact]
    public void EveryModuleKeyHasNameAndSubtitleInBothLanguages()
    {
        foreach (var language in new[] { "en", "zh" })
        {
            var keys = UiStrings.Keys(language);
            foreach (var key in ModuleKeys)
            {
                Assert.Contains($"nav.module.{key}.name", keys);
                Assert.Contains($"nav.module.{key}.subtitle", keys);
            }
        }
    }

    [Fact]
    public void EnglishNavigationTextCarriesNoChinese()
    {
        foreach (var entry in UiStrings.Keys("en").Where(k => k.StartsWith("nav.", StringComparison.Ordinal) || k == "settings.window.title"))
        {
            var value = UiStrings.Get(entry);
            Assert.False(string.IsNullOrWhiteSpace(value), entry);
            Assert.False(value.Any(c => c >= 0x4E00 && c <= 0x9FFF), $"{entry} = {value}");
        }
    }

    [Fact]
    public void ModuleNameAndSubtitle_ResolvePerLanguage()
    {
        Assert.Equal("General", UiStrings.NavModuleName("general"));
        Assert.Equal("Hotkey · Startup · Language · Frequency", UiStrings.NavModuleSubtitle("general"));
        Assert.Equal("Beacon Settings", UiStrings.SettingsWindowTitle);
        UiStrings.SetLanguage("zh");
        Assert.Equal("常规", UiStrings.NavModuleName("general"));
        Assert.Equal("热键 · 自启 · 语言 · 频率", UiStrings.NavModuleSubtitle("general"));
        Assert.Equal("Beacon 设置", UiStrings.SettingsWindowTitle);
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Fact]
    public void UnregisteredModuleKey_FallsBackToKeyOrEmpty()
    {
        Assert.Equal("nope", UiStrings.NavModuleName("nope"));
        Assert.Equal("", UiStrings.NavModuleSubtitle("nope"));
        Assert.DoesNotContain("nav.module.", UiStrings.NavModuleName("nope"));
    }

    [Fact]
    public void HeaderTemplates_KeepSlotsPerLanguage()
    {
        Assert.Equal("Settings · 23 modules", UiStrings.NavHeaderAll(23));
        Assert.Equal("Settings · 2/23 modules match \"GitHub\"", UiStrings.NavHeaderFiltered(2, 23, "GitHub"));
        Assert.Equal(" · 3 settings", UiStrings.NavHeaderFieldHits(3));
        Assert.Equal("GitHub icon", UiStrings.NavIconName("GitHub"));
        Assert.Equal("Enable GitHub", UiStrings.NavToggleName("GitHub"));
        Assert.Equal("Data sources", UiStrings.NavGroupSources);
        Assert.Equal("Backup & diagnostics", UiStrings.NavGroupAdvanced);
        UiStrings.SetLanguage("zh");
        Assert.Equal("配置中心 · 23 个模块", UiStrings.NavHeaderAll(23));
        Assert.Equal("配置中心 · 2/23 个模块匹配「GitHub」", UiStrings.NavHeaderFiltered(2, 23, "GitHub"));
        Assert.Equal(" · 3 设置项", UiStrings.NavHeaderFieldHits(3));
        Assert.Equal("GitHub 图标", UiStrings.NavIconName("GitHub"));
        Assert.Equal("GitHub 启用", UiStrings.NavToggleName("GitHub"));
        Assert.Equal("数据来源", UiStrings.NavGroupSources);
        Assert.Equal("备份与诊断", UiStrings.NavGroupAdvanced);
        UiStrings.SetLanguage("en"); // 收尾复位
    }
}
