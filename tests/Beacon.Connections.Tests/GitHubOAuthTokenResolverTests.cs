using System.Net;
using Beacon.Core.Abstractions;
using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Connections.Tests;

/// <summary>BEACON-OAUTH-002：短效 token 自动续期全链路（换票 → DPAPI 写回 → 缓存换新客户端 → 失败降级）。</summary>
public sealed class GitHubOAuthTokenResolverTests
{
    private static readonly ConnectionConfig Connection = new()
    {
        Id = "gh-main",
        Type = "github",
        Endpoint = "https://api.github.com/",
        CredentialRef = "conn:gh-main",
        Settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [GitHubOAuthTokenResolver.ClientIdSettingKey] = "test-client-id",
        },
    };

    private static ConnectionContext Context(SecretStoreStub secrets) => new() { Secrets = secrets };

    private static SecretStoreStub SecretsWithExpiringToken() => new()
    {
        Secrets =
        {
            [Connection.CredentialRef!] = "ghu_old",
            [GitHubOAuthToken.MetadataRef(Connection.CredentialRef!)] = GitHubOAuthToken.Serialize(
                new GitHubOAuthToken("ghu_old", "ghr_old", DateTimeOffset.UtcNow.AddMinutes(-1), "repo")),
        },
    };

    [Fact]
    public async Task ResolveAsync_RefreshesExpiredToken_AndWritesBackBothSlots()
    {
        var handler = new FakeHttpMessageHandler();
        string? body = null;
        handler.Responder = request =>
        {
            // 在 Fake handler 内读请求体：真实 HttpClient 返回后会释放 FormUrlEncodedContent。
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new FakeHttpResponse(HttpStatusCode.OK, """
                {"access_token":"ghu_new","refresh_token":"ghr_new","expires_in":28800,"scope":"repo"}
                """);
        };
        GitHubOAuthRefresher.ClientFactoryForTests = () => new HttpClient(handler);
        var secrets = SecretsWithExpiringToken();
        try
        {
            var token = await GitHubOAuthTokenResolver.ResolveAsync(Connection, Context(secrets), CancellationToken.None);

            Assert.NotNull(token);
            Assert.Equal("ghu_new", token.AccessToken);
            Assert.Equal("ghu_new", secrets.Secrets[Connection.CredentialRef!]);
            var stored = GitHubOAuthToken.TryDeserialize(secrets.Secrets[GitHubOAuthToken.MetadataRef(Connection.CredentialRef!)]);
            Assert.Equal("ghr_new", stored?.RefreshToken);
            Assert.NotNull(stored?.ExpiresAt);

            Assert.Equal("https://github.com/login/oauth/access_token", handler.Requests[0].RequestUri!.ToString());
            Assert.Contains("client_id=test-client-id", body);
            Assert.Contains("grant_type=refresh_token", body);
            Assert.Contains("refresh_token=ghr_old", body);
        }
        finally
        {
            GitHubOAuthRefresher.ClientFactoryForTests = null;
            GitHubOAuthTokenResolver.ClearGatesForTests();
        }
    }

    [Fact]
    public async Task ResolveAsync_ChangedToken_YieldsNewCachedClient()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.OK, """
            {"access_token":"ghu_new","refresh_token":"ghr_new","expires_in":28800}
            """);
        GitHubOAuthRefresher.ClientFactoryForTests = () => new HttpClient(handler);
        var secrets = SecretsWithExpiringToken();
        var context = Context(secrets);
        try
        {
            // before 用「尚未到期」的同一 token 建缓存项；之后才把元数据改成到期，触发刷新。
            var beforeSecrets = new SecretStoreStub
            {
                Secrets =
                {
                    [Connection.CredentialRef!] = "ghu_old",
                    [GitHubOAuthToken.MetadataRef(Connection.CredentialRef!)] = GitHubOAuthToken.Serialize(
                        new GitHubOAuthToken("ghu_old", "ghr_old", DateTimeOffset.UtcNow.AddHours(8), "repo")),
                },
            };
            var before = GitHubClientCache.Get(Connection, Context(beforeSecrets));
            var after = await GitHubClientCache.GetAsync(Connection, context, CancellationToken.None);

            Assert.NotSame(before, after);
            Assert.Same(after, await GitHubClientCache.GetAsync(Connection, context, CancellationToken.None));
        }
        finally
        {
            GitHubClientCache.ClearForTests();
            GitHubOAuthRefresher.ClientFactoryForTests = null;
            GitHubOAuthTokenResolver.ClearGatesForTests();
        }
    }

    [Fact]
    public async Task ResolveAsync_ResponseWithoutRotatedRefreshToken_KeepsOldOne()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.OK, """
            {"access_token":"ghu_new","expires_in":28800}
            """);
        GitHubOAuthRefresher.ClientFactoryForTests = () => new HttpClient(handler);
        var secrets = SecretsWithExpiringToken();
        try
        {
            var token = await GitHubOAuthTokenResolver.ResolveAsync(Connection, Context(secrets), CancellationToken.None);

            Assert.Equal("ghr_old", token?.RefreshToken);
            var stored = GitHubOAuthToken.TryDeserialize(secrets.Secrets[GitHubOAuthToken.MetadataRef(Connection.CredentialRef!)]);
            Assert.Equal("ghr_old", stored?.RefreshToken);
        }
        finally
        {
            GitHubOAuthRefresher.ClientFactoryForTests = null;
            GitHubOAuthTokenResolver.ClearGatesForTests();
        }
    }

    [Fact]
    public async Task ResolveAsync_BadRefreshToken_ClearsCredentialsAndRequiresReauth()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.BadRequest, "{\"error\":\"bad_refresh_token\"}");
        GitHubOAuthRefresher.ClientFactoryForTests = () => new HttpClient(handler);
        var secrets = SecretsWithExpiringToken();
        try
        {
            var exception = await Assert.ThrowsAsync<ConnectionException>(() =>
                GitHubOAuthTokenResolver.ResolveAsync(Connection, Context(secrets), CancellationToken.None));

            Assert.Equal(ConnectionHealthState.Unauthorized, exception.Health);
            Assert.False(secrets.Secrets.ContainsKey(Connection.CredentialRef!));
            Assert.False(secrets.Secrets.ContainsKey(GitHubOAuthToken.MetadataRef(Connection.CredentialRef!)));
        }
        finally
        {
            GitHubOAuthRefresher.ClientFactoryForTests = null;
            GitHubOAuthTokenResolver.ClearGatesForTests();
        }
    }

    [Fact]
    public async Task ResolveAsync_TransientFailure_KeepsOldTokenForRetry()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.BadRequest, "{\"error\":\"temporarily_unavailable\"}");
        GitHubOAuthRefresher.ClientFactoryForTests = () => new HttpClient(handler);
        var secrets = SecretsWithExpiringToken();
        try
        {
            var token = await GitHubOAuthTokenResolver.ResolveAsync(Connection, Context(secrets), CancellationToken.None);

            Assert.Equal("ghu_old", token?.AccessToken);
            Assert.Equal("ghu_old", secrets.Secrets[Connection.CredentialRef!]);
        }
        finally
        {
            GitHubOAuthRefresher.ClientFactoryForTests = null;
            GitHubOAuthTokenResolver.ClearGatesForTests();
        }
    }

    [Fact]
    public async Task ResolveAsync_LegacyPatAndNoMetadata_DoesNoNetwork()
    {
        var handler = new FakeHttpMessageHandler();
        GitHubOAuthRefresher.ClientFactoryForTests = () => new HttpClient(handler);
        var secrets = new SecretStoreStub { Secrets = { [Connection.CredentialRef!] = "ghp_legacy" } };
        try
        {
            var token = await GitHubOAuthTokenResolver.ResolveAsync(Connection, Context(secrets), CancellationToken.None);

            Assert.Equal("ghp_legacy", token?.AccessToken);
            Assert.Empty(handler.Requests);
        }
        finally
        {
            GitHubOAuthRefresher.ClientFactoryForTests = null;
            GitHubOAuthTokenResolver.ClearGatesForTests();
        }
    }
}
