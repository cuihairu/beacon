using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>BEACON-OAUTH-002：GitHub expiring token 解析/序列化与刷新判定的纯函数覆盖。</summary>
public sealed class GitHubOAuthTokenTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-02T10:00:00Z");

    [Fact]
    public void ParseResponse_WithExpiringToken_CapturesRefreshAndExpiry()
    {
        const string json = """
            {"access_token":"ghu_new","refresh_token":"ghr_new","expires_in":28800,"scope":"repo read:org offline_access"}
            """;

        var token = GitHubOAuthToken.ParseResponse(json, Now);

        Assert.NotNull(token);
        Assert.Equal("ghu_new", token.AccessToken);
        Assert.Equal("ghr_new", token.RefreshToken);
        Assert.Equal(Now.AddHours(8), token.ExpiresAt);
        Assert.Contains("offline_access", token.Scope);
    }

    [Fact]
    public void ParseResponse_WithoutExpiry_KeepsLegacyLongLivedToken()
    {
        var token = GitHubOAuthToken.ParseResponse("{\"access_token\":\"ghp_legacy\"}", Now);

        Assert.NotNull(token);
        Assert.Equal("ghp_legacy", token.AccessToken);
        Assert.Null(token.RefreshToken);
        Assert.Null(token.ExpiresAt);
        Assert.False(GitHubOAuthToken.NeedsRefresh(token.ExpiresAt, Now));
    }

    [Fact]
    public void ParseResponse_ErrorOrMissingToken_ReturnsNull()
    {
        Assert.Null(GitHubOAuthToken.ParseResponse("{\"error\":\"access_denied\"}", Now));
        Assert.Null(GitHubOAuthToken.ParseResponse("{}", Now));
        Assert.Null(GitHubOAuthToken.ParseResponse("not json", Now));
    }

    [Fact]
    public void NeedsRefresh_UsesFiveMinuteSkew_AndIgnoresNullExpiry()
    {
        Assert.False(GitHubOAuthToken.NeedsRefresh(null, Now));
        Assert.False(GitHubOAuthToken.NeedsRefresh(Now.AddMinutes(6), Now));
        Assert.True(GitHubOAuthToken.NeedsRefresh(Now.AddMinutes(4), Now));
        Assert.True(GitHubOAuthToken.NeedsRefresh(Now.AddMinutes(-1), Now));
    }

    [Fact]
    public void Serialize_RoundTrips_TokenMetadata()
    {
        var token = new GitHubOAuthToken("ghu_1", "ghr_1", Now.AddHours(8), "repo");

        var restored = GitHubOAuthToken.TryDeserialize(GitHubOAuthToken.Serialize(token));

        Assert.Equal(token, restored);
        Assert.Null(GitHubOAuthToken.TryDeserialize("bad json"));
    }

    [Fact]
    public void MetadataRef_DerivesSeparateDpapiSlot()
    {
        Assert.Equal("conn:gh-main:oauth", GitHubOAuthToken.MetadataRef("conn:gh-main"));
    }

    [Theory]
    [InlineData("bad_refresh_token", true)]
    [InlineData("invalid_grant", true)]
    [InlineData("temporarily_unavailable", false)]
    [InlineData(null, false)]
    public void RefreshError_ReauthClassification(string? error, bool expected)
    {
        Assert.Equal(expected, DeviceFlowStateMachine.IsReauthRequiredError(error));
    }
}
