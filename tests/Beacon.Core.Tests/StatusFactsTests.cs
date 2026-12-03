using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>聚合状态语义口径：Success+Info=ok、Info 归一化为 Success、三态分级。</summary>
public sealed class StatusFactsTests
{
    [Theory]
    [InlineData(Severity.Success, Severity.Success)]
    [InlineData(Severity.Info, Severity.Success)] // 核心：信息态归一为正常
    [InlineData(Severity.Warning, Severity.Warning)]
    [InlineData(Severity.Error, Severity.Error)]
    [InlineData(Severity.Critical, Severity.Error)] // 三态收敛：Critical 折叠为 Error，四宿主同色
    public void Normalize_FoldsToTrinary(Severity input, Severity expected)
        => Assert.Equal(expected, StatusFacts.Normalize(input));

    [Theory]
    [InlineData(new Severity[0], Severity.Success)]
    [InlineData(new[] { Severity.Info }, Severity.Success)]
    [InlineData(new[] { Severity.Success, Severity.Info }, Severity.Success)]
    [InlineData(new[] { Severity.Info, Severity.Warning }, Severity.Warning)]
    [InlineData(new[] { Severity.Info, Severity.Error }, Severity.Error)]
    [InlineData(new[] { Severity.Warning, Severity.Critical }, Severity.Error)] // Critical 折叠
    public void OverallOf_PureInfoIsSuccess(Severity[] input, Severity expected)
        => Assert.Equal(expected, StatusFacts.OverallOf(input));

    /// <summary>钉死 MAJOR-1 回归：走 Normalize 的托盘/岛灯与走三态的胶囊/看板 chip 必须同色。
    /// 覆盖全 Severity 乘积，任何一条路径漏折叠 Critical 或 Info 都会让此测试红。</summary>
    [Theory]
    [InlineData(Severity.Success)]
    [InlineData(Severity.Info)]
    [InlineData(Severity.Warning)]
    [InlineData(Severity.Error)]
    [InlineData(Severity.Critical)]
    public void Normalize_MatchesTrinaryPath_ForSingleSeverity(Severity severity)
    {
        var viaNormalize = StatusFacts.Normalize(severity);
        var (ok, warn, error) = StatusFacts.Counts([severity]);
        var viaTrinary = StatusFacts.ToSeverity(StatusFacts.Classify(warn, error));
        Assert.Equal(viaTrinary, viaNormalize);
    }

    /// <summary>整体聚合路径：OverallOf（Max∘Normalize）必须与 Classify(Counts) 三态路径一致。</summary>
    [Theory]
    [InlineData(new Severity[0])]
    [InlineData(new[] { Severity.Info, Severity.Info })]
    [InlineData(new[] { Severity.Success, Severity.Warning })]
    [InlineData(new[] { Severity.Warning, Severity.Error })]
    [InlineData(new[] { Severity.Error, Severity.Critical })]
    [InlineData(new[] { Severity.Info, Severity.Warning, Severity.Critical })]
    public void OverallOf_MatchesClassifyPath(Severity[] input)
    {
        var (_, warn, error) = StatusFacts.Counts(input);
        Assert.Equal(
            StatusFacts.ToSeverity(StatusFacts.Classify(warn, error)),
            StatusFacts.OverallOf(input));
    }

    [Fact]
    public void Counts_InfoCountsAsOk()
    {
        var c = StatusFacts.Counts([
            Severity.Success, Severity.Info, Severity.Info,
            Severity.Warning, Severity.Error, Severity.Critical,
        ]);
        Assert.Equal((3, 1, 2), c);
    }

    [Fact]
    public void Counts_EmptyIsAllZero()
        => Assert.Equal((0, 0, 0), StatusFacts.Counts([]));

    [Theory]
    [InlineData(0, 0, StatusFacts.Tier.Ok)]
    [InlineData(5, 0, StatusFacts.Tier.Warn)] // 5 warn, 0 error → Warn
    [InlineData(1, 0, StatusFacts.Tier.Warn)] // 1 warn, 0 error → Warn
    [InlineData(0, 1, StatusFacts.Tier.Error)] // 0 warn, 1 error → Error
    [InlineData(2, 1, StatusFacts.Tier.Error)] // error 压过 warn
    public void Classify_ErrorDominates(int warn, int error, StatusFacts.Tier expected)
        => Assert.Equal(expected, StatusFacts.Classify(warn, error));

    [Theory]
    [InlineData(StatusFacts.Tier.Ok, Severity.Success)]
    [InlineData(StatusFacts.Tier.Warn, Severity.Warning)]
    [InlineData(StatusFacts.Tier.Error, Severity.Error)]
    public void ToSeverity_MapsBack(StatusFacts.Tier tier, Severity expected)
        => Assert.Equal(expected, StatusFacts.ToSeverity(tier));

    [Theory]
    [InlineData(StatusFacts.Tier.Ok, "board.statusNormal", "success")]
    [InlineData(StatusFacts.Tier.Warn, "board.statusWarn", "warning")]
    [InlineData(StatusFacts.Tier.Error, "board.statusError", "error")]
    public void TextAndColorKeys_AreStable(StatusFacts.Tier tier, string textKey, string colorKey)
    {
        Assert.Equal(textKey, StatusFacts.TextKey(tier));
        Assert.Equal(colorKey, StatusFacts.ColorKey(tier));
    }

    [Fact]
    public void Text_ReturnsLocalizedNonEmpty()
    {
        Assert.False(string.IsNullOrEmpty(StatusFacts.Text(StatusFacts.Tier.Ok)));
        Assert.False(string.IsNullOrEmpty(StatusFacts.Text(StatusFacts.Tier.Warn)));
        Assert.False(string.IsNullOrEmpty(StatusFacts.Text(StatusFacts.Tier.Error)));
    }
}
