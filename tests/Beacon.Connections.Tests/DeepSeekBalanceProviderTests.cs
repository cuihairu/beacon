using System.Net;
using Beacon.Core.Abstractions;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Beacon.Core.Services;

namespace Beacon.Connections.Tests;

/// <summary>deepseek.balance（开放平台余额，positioning P0 #5）：响应解析（字符串金额）、余额阈值、Bearer 认证。</summary>
[Collection("UiStrings")]
public sealed class DeepSeekBalanceProviderTests : IDisposable
{
    public DeepSeekBalanceProviderTests()
    {
        UiStrings.SetLanguage("en"); // 批 2b-1：异常文案按语言解析，钉 en 断言（双语覆盖由门测试承担）
    }

    public void Dispose() => UiStrings.SetLanguage("en"); // 收尾归位（语言是静态全局量）


    private const string Body = """
        {
          "is_available": true,
          "balance_infos": [
            { "currency": "CNY", "total_balance": "110.00", "granted_balance": "10.00", "topped_up_balance": "100.00" }
          ]
        }
        """;

    private static ConnectionConfig Connection(string? endpoint = null) => new()
    {
        Id = "deepseek",
        Type = "deepseek",
        Endpoint = endpoint, // 可空：走默认 /user/balance
        CredentialRef = "conn:deepseek",
    };

    private static WidgetConfig Widget(Dictionary<string, string>? config = null) => new()
    {
        Id = "w-deepseek",
        Type = DeepSeekWidgetDescriptors.BalanceType,
        ConnectionId = "deepseek",
        Config = config ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
    };

    private static ConnectionContext Ctx()
    {
        var secrets = new SecretStoreStub();
        secrets.Secrets["conn:deepseek"] = "sk-deepseek-001";
        return new ConnectionContext { Secrets = secrets };
    }

    private static (DeepSeekBalanceProvider Provider, FakeHttpMessageHandler Http) Faked(HttpStatusCode status, string body)
    {
        var http = new FakeHttpMessageHandler { Responder = _ => new FakeHttpResponse(status, body) };
        return (new DeepSeekBalanceProvider(http), http);
    }

    // ---- 响应解析 ----

    [Fact]
    public void ParseBalance_ReadsStringAmounts()
    {
        var balance = DeepSeekBalanceProvider.ParseBalance(Body)!;

        Assert.True(balance.IsAvailable);
        Assert.Equal("CNY", balance.Currency);
        Assert.Equal(110.00, balance.Total);
        Assert.Equal(10.00, balance.Granted);
        Assert.Equal(100.00, balance.ToppedUp);
    }

    [Fact]
    public void ParseBalance_NumberAmountsAndAbsentFlag()
    {
        var balance = DeepSeekBalanceProvider.ParseBalance(
            """{"balance_infos":[{"currency":"USD","total_balance":4.5}]}""")!;

        Assert.True(balance.IsAvailable); // is_available 缺省按可用
        Assert.Equal("USD", balance.Currency);
        Assert.Equal(4.5, balance.Total);
        Assert.Null(balance.Granted);
    }

    [Theory]
    [InlineData("{}")] // 无 balance_infos
    [InlineData("""{"balance_infos":[]}""")] // 空数组
    [InlineData("""{"balance_infos":[{"currency":"CNY"}]}""")] // 条目无 total_balance
    [InlineData("not json")]
    public void ParseBalance_InvalidPayloads_ReturnNull(string json)
    {
        Assert.Null(DeepSeekBalanceProvider.ParseBalance(json));
    }

    // ---- 级别阈值 ----

    public static TheoryData<bool, double, double, double, Severity> SeverityCases => new()
    {
        { true, 110, 20, 5, Severity.Success },
        { true, 20, 20, 5, Severity.Warning }, // 边界含阈值
        { true, 5.01, 20, 5, Severity.Warning },
        { true, 5, 20, 5, Severity.Error },
        { true, 4.9, 20, 5, Severity.Error },
        { false, 110, 20, 5, Severity.Error }, // is_available=false 直接报错
        { true, 5, 10, 2, Severity.Warning }, // 自定义阈值
    };

    [Theory]
    [MemberData(nameof(SeverityCases))]
    public void MapSeverity_Thresholds(bool isAvailable, double total, double warnBelow, double errorBelow, Severity expected)
    {
        Assert.Equal(expected, DeepSeekBalanceProvider.MapSeverity(isAvailable, total, warnBelow, errorBelow));
    }

    // ---- 摘要 ----

    [Fact]
    public void Summarize_CurrencySymbolsAndGrantedNote()
    {
        var cny = DeepSeekBalanceProvider.ParseBalance(Body)!;
        Assert.Equal("DeepSeek · ¥110.00（含赠 ¥10.00）", DeepSeekBalanceProvider.Summarize("DeepSeek", cny));

        var usd = DeepSeekBalanceProvider.ParseBalance("""{"balance_infos":[{"currency":"USD","total_balance":"4.50"}]}""")!;
        Assert.Equal("DeepSeek · $4.50", DeepSeekBalanceProvider.Summarize("DeepSeek", usd));

        var eur = DeepSeekBalanceProvider.ParseBalance("""{"balance_infos":[{"currency":"EUR","total_balance":"7"}]}""")!;
        Assert.Equal("DeepSeek · 7.00 EUR", DeepSeekBalanceProvider.Summarize("DeepSeek", eur));
    }

    // ---- 端到端 ----

    [Fact]
    public async Task GetStateAsync_SummaryPayloadAndBearerAuth()
    {
        var (provider, http) = Faked(HttpStatusCode.OK, Body);

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx(), CancellationToken.None);

        Assert.Equal(Severity.Success, state!.Severity);
        Assert.Equal(LifecycleState.Success, state.Lifecycle);
        Assert.Equal("DeepSeek · ¥110.00（含赠 ¥10.00）", state.Summary);
        Assert.Equal("CNY", state.Payload["currency"]);
        Assert.Equal("110.00", state.Payload["total"]);
        Assert.Equal("api", state.Payload["usage_source"]); // 官方余额接口直连口径
        Assert.Equal("https://platform.deepseek.com/usage", state.DetailUrl);

        var hasAuth = http.Requests[0].Headers.TryGetValues("Authorization", out var authorization);
        Assert.True(hasAuth);
        Assert.Equal("Bearer sk-deepseek-001", string.Join(",", authorization!));
        Assert.Equal(DeepSeekBalanceProvider.DefaultEndpoint + "/user/balance", http.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task GetStateAsync_LowBalanceEscalates()
    {
        var (provider, _) = Faked(HttpStatusCode.OK, """{"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"3.20"}]}""");

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx(), CancellationToken.None);

        Assert.Equal(Severity.Error, state!.Severity); // 3.20 ≤ 5
        Assert.Equal(LifecycleState.Failed, state.Lifecycle);
    }

    [Fact]
    public async Task GetStateAsync_InsufficientBalanceFlag_IsError()
    {
        var (provider, _) = Faked(HttpStatusCode.OK, """{"is_available":false,"balance_infos":[{"currency":"CNY","total_balance":"999"}]}""");

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx(), CancellationToken.None);

        Assert.Equal(Severity.Error, state!.Severity);
    }

    [Fact]
    public async Task GetStateAsync_EmptyBalance_ThrowsDegraded()
    {
        var (provider, _) = Faked(HttpStatusCode.OK, "{}");

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), Connection(), Ctx(), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health);
    }

    [Fact]
    public async Task TestAsync_HealthyOn2xx_UnauthorizedOn401()
    {
        var http = new FakeHttpMessageHandler();
        var provider = new DeepSeekConnectionProvider(http);

        http.Responder = _ => new FakeHttpResponse(HttpStatusCode.OK, Body);
        var healthy = (await provider.TestAsync(Connection(), Ctx(), CancellationToken.None)).Health;

        http.Responder = _ => new FakeHttpResponse(HttpStatusCode.Unauthorized, "{}");
        var unauthorized = (await provider.TestAsync(Connection(), Ctx(), CancellationToken.None)).Health;

        Assert.Equal(ConnectionHealthState.Healthy, healthy);
        Assert.Equal(ConnectionHealthState.Unauthorized, unauthorized);
    }

    [Fact]
    public async Task TestAsync_2xxWithoutBalanceData_ReturnsDegraded()
    {
        // CI 实证根因回归：连接端点填 base 时旧实现请求落在 / 上，200 假阳性掩盖 tile 拉取失败
        var http = new FakeHttpMessageHandler { Responder = _ => new FakeHttpResponse(HttpStatusCode.OK, """{"error":"not a balance response"}""") };
        var provider = new DeepSeekConnectionProvider(http);

        var result = await provider.TestAsync(Connection("http://127.0.0.1:18081"), Ctx(), CancellationToken.None);

        Assert.Equal(ConnectionHealthState.Degraded, result.Health);
        Assert.Equal(UiStrings.Get("conn.err.deepseek.test_no_balance"), result.Detail);
    }

    [Fact]
    public async Task GetStateAsync_BaseEndpoint_AppendsBalancePath()
    {
        var (provider, http) = Faked(HttpStatusCode.OK, Body);

        await provider.GetStateAsync(Widget(), Connection("http://127.0.0.1:18081"), Ctx(), CancellationToken.None);

        Assert.Equal("http://127.0.0.1:18081/user/balance", http.Requests[0].RequestUri!.ToString());
    }

    [Theory]
    [InlineData(null, null)] // 未配置：走默认端点
    [InlineData("http://127.0.0.1:18081", "http://127.0.0.1:18081/user/balance")]
    [InlineData("http://127.0.0.1:18081/", "http://127.0.0.1:18081/user/balance")] // 尾斜杠归一
    [InlineData("https://api.deepseek.com", "https://api.deepseek.com/user/balance")]
    [InlineData("https://proxy.example.com/v1/user/balance", "https://proxy.example.com/v1/user/balance")] // 已带路径原样
    public void ResolveEndpoint_BaseConfigured_AppendsBalancePath(string? configured, string? expected)
        => Assert.Equal(expected, DeepSeekBalanceProvider.ResolveEndpoint(configured));

    // ---- 分支覆盖收口（部分分支 → 全覆盖）：金额不可解析跳过 / 币种缺省 / ReadAmount 边界 / 阈值解析 ----

    [Fact]
    public void ParseBalance_UnparseableAmounts_SkipsToValidEntry()
    {
        // total_balance 不可解析（非数字字符串）跳过，直到可解析条目。
        // 注：1e400 溢出 double 时 .NET TryGetDouble 返回 +∞（非 false），「Number+TryGetDouble false」臂实为死码，不作输入。
        var balance = DeepSeekBalanceProvider.ParseBalance(
            """
            {"balance_infos":[
              {"currency":"CNY","total_balance":"abc"},
              {"currency":"EUR","total_balance":"7"}
            ]}
            """)!;

        Assert.Equal("EUR", balance.Currency);
        Assert.Equal(7, balance.Total);
    }

    [Fact]
    public void ParseBalance_MissingOrNonStringCurrency_DefaultsCny()
    {
        var missing = DeepSeekBalanceProvider.ParseBalance("""{"balance_infos":[{"total_balance":"5"}]}""")!;
        Assert.Equal("CNY", missing.Currency); // 无 currency → 默认 CNY

        var nonString = DeepSeekBalanceProvider.ParseBalance("""{"balance_infos":[{"currency":123,"total_balance":"5"}]}""")!;
        Assert.Equal("CNY", nonString.Currency); // currency 非字符串 → 默认 CNY
    }

    [Fact]
    public void ParseBalance_ReadAmount_NumberOverflowAndUnparseableString()
    {
        var balance = DeepSeekBalanceProvider.ParseBalance(
            """{"balance_infos":[{"currency":"CNY","total_balance":"10","granted_balance":5.5,"topped_up_balance":"abc"}]}""")!;
        Assert.Equal(5.5, balance.Granted); // granted 数字 → 直接读
        Assert.Null(balance.ToppedUp);      // topped_up "abc" 解析不动 → null（字符串 TryParse false 臂）
    }

    [Fact]
    public async Task GetStateAsync_WarnErrorThresholds_ParsedFromConfig()
    {
        var (warningProvider, _) = Faked(HttpStatusCode.OK, """{"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"22.00"}]}""");
        var warning = await warningProvider.GetStateAsync(
            Widget(new Dictionary<string, string> { ["warn_below"] = "25", ["error_below"] = "1" }),
            Connection(), Ctx(), CancellationToken.None);
        Assert.Equal(Severity.Warning, warning!.Severity); // warn_below=25 生效：22 ≤ 25（默认 20 会是 Success）

        var (errorProvider, _) = Faked(HttpStatusCode.OK, """{"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"25.00"}]}""");
        var error = await errorProvider.GetStateAsync(
            Widget(new Dictionary<string, string> { ["warn_below"] = "40", ["error_below"] = "30" }),
            Connection(), Ctx(), CancellationToken.None);
        Assert.Equal(Severity.Error, error!.Severity); // error_below=30 生效：25 ≤ 30（默认 5 会是 Success）

        var (fallbackProvider, _) = Faked(HttpStatusCode.OK, """{"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"22.00"}]}""");
        var fallback = await fallbackProvider.GetStateAsync(
            Widget(new Dictionary<string, string> { ["warn_below"] = "abc", ["error_below"] = "xyz" }),
            Connection(), Ctx(), CancellationToken.None);
        Assert.Equal(Severity.Success, fallback!.Severity); // 两阈值解析不动 → 落默认 20/5：22 > 20 → Success
    }
}
