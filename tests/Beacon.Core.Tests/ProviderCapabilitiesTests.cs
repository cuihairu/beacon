using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>
/// P1-4 能力声明驱动 UI 文案：登记的 provider 每个能力 token 在 en/zh 都有非空短句片段，
/// 英文侧不混中文；四档降级链与 docs/configuration.md 的事实描述对齐。
/// 与 UiStringsTests 同集合串行（语言是静态全局量）。
/// </summary>
[Collection("UiStrings")]
public sealed class ProviderCapabilitiesTests
{
    public ProviderCapabilitiesTests()
    {
        UiStrings.SetLanguage("en"); // 每例归位
    }

    [Fact]
    public void EveryRegisteredProvider_HasBilingualCapabilityFragments()
    {
        Assert.NotEmpty(ProviderCapabilities.All);
        foreach (var language in new[] { "en", "zh" })
        {
            UiStrings.SetLanguage(language);
            var keys = UiStrings.Keys(language);
            foreach (var capability in ProviderCapabilities.All)
            {
                foreach (var token in capability.ReadsTokens)
                {
                    AssertFragment(keys, $"capability.reads.{token}", language);
                }
                AssertFragment(keys, $"capability.credential.{capability.CredentialKind}", language);
                foreach (var tier in capability.FallbackTiers)
                {
                    AssertFragment(keys, $"capability.fallback.{tier}", language);
                }
            }
        }
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    [Theory]
    [InlineData("mimo", "Four descending tiers: console API → LiteLLM gateway accounting → local counter → model-catalog")]
    [InlineData("qwen", "Four-stage probing: official usage API absent → custom usage_endpoint → quota probe")]
    public void FourTierFallbackChain_MatchesConfigurationDoc(string prefix, string docAnchor)
    {
        var capability = ProviderCapabilities.Of(prefix);
        Assert.Equal(4, capability.FallbackTiers.Count);
        var docs = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "configuration.md"));
        Assert.Contains(docAnchor, docs);
    }

    [Fact]
    public void DerivedText_UsesRegisteredCapabilityTokens()
    {
        UiStrings.SetLanguage("en");
        foreach (var capability in ProviderCapabilities.All)
        {
            var reads = UiStrings.ProviderReadsText(capability.Prefix);
            Assert.StartsWith(UiStrings.CapabilityLeadReads, reads, StringComparison.Ordinal);
            Assert.Contains(UiStrings.CapabilityReads(capability.ReadsTokens[0]), reads, StringComparison.Ordinal);

            var empty = UiStrings.ProviderEmptyHintText(capability.Prefix);
            Assert.Contains(UiStrings.CapabilityCredential(capability.CredentialKind), empty, StringComparison.Ordinal);

            var subtitle = UiStrings.NavModuleSubtitle(capability.Prefix);
            Assert.Contains(UiStrings.CapabilityReads(capability.ReadsTokens[0]), subtitle, StringComparison.Ordinal);
        }
        UiStrings.SetLanguage("en"); // 收尾复位
    }

    private static void AssertFragment(IReadOnlyCollection<string> keys, string key, string language)
    {
        Assert.Contains(key, keys);
        var value = UiStrings.Get(key);
        Assert.False(string.IsNullOrWhiteSpace(value), key);
        Assert.NotEqual(key, value); // Get 缺键退键名——退了即视为缺片段
        if (language == "en")
        {
            Assert.False(value.Any(c => c is >= '一' and <= '鿿'), $"{key} = {value}");
        }
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Beacon.sln")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("找不到 Beacon.sln（仓库根）");
    }
}
