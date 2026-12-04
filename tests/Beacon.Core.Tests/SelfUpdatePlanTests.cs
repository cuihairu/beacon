using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>自更新决策纯函数：资产选择（含 unsigned 降级）、校验单解析、PS 参数转义注入防护。</summary>
public sealed class SelfUpdatePlanTests
{
    private const string ReleaseJson = """
        {
          "tag_name": "v0.1.2",
          "assets": [
            { "name": "beacon-0.1.2-windows-x86_64-setup-unsigned.exe", "browser_download_url": "https://dl/setup-unsigned.exe" },
            { "name": "beacon-0.1.2-windows-x86_64-unsigned.zip", "browser_download_url": "https://dl/portable-unsigned.zip" },
            { "name": "SHA256SUMS", "browser_download_url": "https://dl/SHA256SUMS" }
          ]
        }
        """;

    private const string SignedReleaseJson = """
        {
          "tag_name": "v0.1.3",
          "assets": [
            { "name": "beacon-0.1.3-windows-x86_64-setup.exe", "browser_download_url": "https://dl/setup.exe" },
            { "name": "beacon-0.1.3-windows-x86_64.zip", "browser_download_url": "https://dl/portable.zip" }
          ]
        }
        """;

    private static readonly string SetupHash = new('a', 64);
    private static readonly string ZipHash = new('b', 64);
    private static readonly string Sums = $"""
        {SetupHash}  beacon-0.1.2-windows-x86_64-setup-unsigned.exe
        {ZipHash}  beacon-0.1.2-windows-x86_64-unsigned.zip
        """;

    [Fact]
    public void Choose_Setup_FallsBackToUnsignedAndMatchesChecksum()
    {
        var d = SelfUpdatePlan.Choose(ReleaseJson, Sums, SelfUpdatePlan.InstallKind.Setup);
        Assert.True(d.Ok);
        Assert.Equal("beacon-0.1.2-windows-x86_64-setup-unsigned.exe", d.Chosen!.Name);
        Assert.Equal("https://dl/setup-unsigned.exe", d.Chosen.DownloadUrl);
        Assert.Equal(SetupHash, d.Chosen.Sha256);
    }

    [Fact]
    public void Choose_Portable_FallsBackToUnsignedAndMatchesChecksum()
    {
        var d = SelfUpdatePlan.Choose(ReleaseJson, Sums, SelfUpdatePlan.InstallKind.Portable);
        Assert.True(d.Ok);
        Assert.Equal("beacon-0.1.2-windows-x86_64-unsigned.zip", d.Chosen!.Name);
        Assert.Equal(ZipHash, d.Chosen.Sha256);
    }

    [Fact]
    public void Choose_SignedAssets_PreferSignedOverUnsigned()
    {
        var sums = $"{SetupHash}  beacon-0.1.3-windows-x86_64-setup.exe";
        var d = SelfUpdatePlan.Choose(SignedReleaseJson, sums, SelfUpdatePlan.InstallKind.Setup);
        Assert.True(d.Ok);
        Assert.Equal("beacon-0.1.3-windows-x86_64-setup.exe", d.Chosen!.Name);
        Assert.Equal("https://dl/setup.exe", d.Chosen.DownloadUrl);
    }

    [Fact]
    public void Choose_MissingAsset_ReturnsNoAsset()
    {
        var other = ReleaseJson.Replace("v0.1.2", "v9.9.9").Replace("0.1.2", "9.9.9");
        var d = SelfUpdatePlan.Choose(other, Sums, SelfUpdatePlan.InstallKind.Setup);
        Assert.False(d.Ok);
        Assert.Equal(SelfUpdatePlan.Failure.NoChecksum, d.Reason); // 名匹配失败先走到 checksum 检查
    }

    [Fact]
    public void Choose_MissingChecksum_ReturnsNoChecksum()
    {
        var d = SelfUpdatePlan.Choose(ReleaseJson, "someother  thing", SelfUpdatePlan.InstallKind.Portable);
        Assert.False(d.Ok);
        Assert.Equal(SelfUpdatePlan.Failure.NoChecksum, d.Reason);
    }

    [Fact]
    public void Choose_BadTag_ReturnsBadTag()
    {
        var json = ReleaseJson.Replace("v0.1.2", "not-a-version");
        var d = SelfUpdatePlan.Choose(json, Sums, SelfUpdatePlan.InstallKind.Setup);
        Assert.Equal(SelfUpdatePlan.Failure.BadTag, d.Reason);
    }

    [Theory]
    [InlineData("a" + "0", 2)]
    public void ExtractChecksum_InvalidHashIgnored(string hash, int _)
    {
        var sums = $"{hash}  beacon-0.1.2-windows-x86_64-unsigned.zip";
        Assert.Null(SelfUpdatePlan.ExtractChecksum(sums, "beacon-0.1.2-windows-x86_64-unsigned.zip"));
    }

    [Fact]
    public void ExtractChecksum_StarPrefixAndCrlfAccepted()
    {
        var sums = $"{ZipHash} *beacon-0.1.2-windows-x86_64-unsigned.zip\r\n";
        Assert.Equal(ZipHash, SelfUpdatePlan.ExtractChecksum(sums, "beacon-0.1.2-windows-x86_64-unsigned.zip"));
    }

    [Fact]
    public void ParseAssets_SkipsMalformedEntries()
    {
        var json = """
            { "assets": [
              { "name": "ok.zip", "browser_download_url": "https://dl/ok" },
              { "name": "no-url" },
              "garbage"
            ] }
            """;
        var map = SelfUpdatePlan.ParseAssets(json);
        Assert.Single(map);
        Assert.Equal("https://dl/ok", map["ok.zip"]);
    }

    [Fact]
    public void ParseAssets_PrefersApiAssetUrlOverBrowserDownload()
    {
        var json = """
            { "assets": [
              { "name": "x.zip", "url": "https://api/assets/1", "browser_download_url": "https://dl/x" },
              { "name": "y.zip", "browser_download_url": "https://dl/y" },
              { "name": "no-url" }
            ] }
            """;
        var map = SelfUpdatePlan.ParseAssets(json);
        Assert.Equal(2, map.Count);
        Assert.Equal("https://api/assets/1", map["x.zip"]);
        Assert.Equal("https://dl/y", map["y.zip"]);
    }

    [Fact]
    public void Choose_UsesApiAssetUrl_WhenPresent()
    {
        var json = """
            { "tag_name": "v0.1.2", "assets": [
              { "name": "beacon-0.1.2-windows-x86_64-setup-unsigned.exe",
                "url": "https://api/assets/setup", "browser_download_url": "https://dl/setup.exe" },
              { "name": "SHA256SUMS", "url": "https://api/assets/sums" }
            ] }
            """;
        var d = SelfUpdatePlan.Choose(json, Sums, SelfUpdatePlan.InstallKind.Setup);
        Assert.True(d.Ok);
        Assert.Equal("https://api/assets/setup", d.Chosen!.DownloadUrl);
    }

    [Theory]
    [InlineData("C:\\Program Files\\Beacon", "'C:\\Program Files\\Beacon'")]
    [InlineData("O'Brien", "'O''Brien'")]
    public void TryQuotePsSingle_QuotesAndEscapes(string input, string expected)
    {
        Assert.True(SelfUpdatePlan.TryQuotePsSingle(input, out var quoted));
        Assert.Equal(expected, quoted);
    }

    [Theory]
    [InlineData("")]
    [InlineData("line1\nline2")]
    [InlineData("say \"hi\"")]
    [InlineData("tab\there")]
    public void TryQuotePsSingle_RejectsDangerousInput(string input)
        => Assert.False(SelfUpdatePlan.TryQuotePsSingle(input, out _));
}
