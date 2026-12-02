using System.Net;
using Beacon.Core.Abstractions;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Beacon.Core.Services;

namespace Beacon.Connections.Tests;

/// <summary>
/// mimo.usage（小米 MiMo 开放平台，三档探测后如实降级）：控制台真实响应形状（monthUsage/usage 块
/// + 0-1 比例 percent，2026-10-11 实抓）、旧防御键名兜底、模型目录解析、缺 Key/401/5xx 分级、
/// 无用量口时 Info 卡如实标注、自定义 usage_endpoint 百分比形状出数/认不出显式 Degraded（2026-10-13
/// 用户令：卡面不再原样透传远端原文——「最近升级」事件，透传把端点返回的 status/plan 文本印上卡面）。
/// </summary>
[Collection("UiStrings")]
public sealed class MiMoUsageProviderTests : IDisposable
{
    public MiMoUsageProviderTests()
    {
        UiStrings.SetLanguage("en"); // 批 2b-1：异常文案按语言解析，钉 en 断言（双语覆盖由门测试承担）
    }

    public void Dispose() => UiStrings.SetLanguage("en"); // 收尾归位（语言是静态全局量）


    private const string ModelsBody = """
        {"object":"list","data":[{"id":"mimo-v2.5","object":"model","owned_by":"xiaomi"},{"id":"mimo-v2.5-pro","object":"model","owned_by":"xiaomi"}]}
        """;

    // 控制台真实响应形状（2026-10-11 用户实抓 GET /api/v1/tokenPlan/usage；percent 是 0-1 比例）
    private const string RealConsoleBody = """
        {"code":0,"message":"","data":{"monthUsage":{"percent":0.0007,"items":[{"name":"month_total_token","used":90912620,"limit":132000000000,"percent":0.0007}]},"usage":{"percent":0.00,"items":[{"name":"plan_total_token","used":90912620,"limit":132000000000,"percent":0.00},{"name":"compensation_total_token","used":0,"limit":0,"percent":0}]}}}
        """;

    private static ConnectionConfig Connection(Dictionary<string, string>? settings = null, string? credentialRef = "conn:mimo") => new()
    {
        Id = "mimo-main",
        Type = "mimo",
        CredentialRef = credentialRef,
        Settings = settings ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
    };

    private static WidgetConfig Widget(Dictionary<string, string>? config = null) => new()
    {
        Id = "w-mimo",
        Type = MiMoWidgetDescriptors.UsageType,
        ConnectionId = "mimo-main",
        Config = config ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
    };

    private static ConnectionContext Ctx(string? secret = null, string? consoleCookie = null, string? litellmKey = null)
    {
        var secrets = new SecretStoreStub();
        if (secret is not null)
        {
            secrets.Secrets["conn:mimo"] = secret;
        }
        if (consoleCookie is not null)
        {
            secrets.Secrets["mimo:console"] = consoleCookie; // 档① 控制台登录态（默认 ref）
        }
        if (litellmKey is not null)
        {
            secrets.Secrets["mimo:litellm"] = litellmKey; // 档② 网关记账（默认 ref）
        }
        return new ConnectionContext { Secrets = secrets };
    }

    private static (MiMoUsageProvider Provider, FakeHttpMessageHandler Http) Faked(HttpStatusCode status, string body) => Faked(_ => new FakeHttpResponse(status, body));

    private static (MiMoUsageProvider Provider, FakeHttpMessageHandler Http) Faked(Func<HttpRequestMessage, FakeHttpResponse> respond)
    {
        var http = new FakeHttpMessageHandler { Responder = respond };
        return (new MiMoUsageProvider(http), http);
    }

    // ---- 模型目录（官方真数据） ----

    [Fact]
    public void ParseCatalog_MapsModelIds()
    {
        var catalog = MiMoUsageProvider.ParseCatalog(ModelsBody);

        Assert.Equal(2, catalog.Models);
        Assert.Equal(["mimo-v2.5", "mimo-v2.5-pro"], catalog.Ids);
    }

    [Fact]
    public void ParseCatalog_MissingDataArray_ThrowsDegraded()
    {
        var exception = Assert.Throws<ConnectionException>(() => MiMoUsageProvider.ParseCatalog("""{"object":"list"}"""));
        Assert.Equal(ConnectionHealthState.Degraded, exception.Health);
    }

    [Fact]
    public async Task GetStateAsync_NoUsageEndpoint_ReportsCatalogWithHonestUsageLabel()
    {
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, ModelsBody);
        });

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test"), CancellationToken.None);

        Assert.NotNull(state);
        Assert.Equal(Severity.Info, state!.Severity);
        Assert.Contains("2 模型可用", state.Summary); // 模型数留次行信息
        Assert.Contains("plan-manage", state.Summary); // 批6 用户令：URL 页口径说明（套餐用量去控制台看）
        Assert.Equal("unavailable", state.Payload["usage_source"]); // 如实口径：不编数字
        Assert.Equal("无额度口", state.Payload["value_text"]); // 额度位显式文本，模型数不冒充额度
        Assert.Equal("https://platform.xiaomimimo.com/console/plan-manage", state.DetailUrl);
        // 连通性走官方 /models（Bearer 验证：MiMo key 实测 200）
        Assert.NotNull(captured);
        Assert.EndsWith("/models", captured!.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer", captured.Headers.Authorization?.Scheme);
        Assert.Equal("sk-test", captured.Headers.Authorization?.Parameter);
    }

    // ---- 档① 控制台套餐用量（plan-manage 页口径，批6 用户令：已用/总量/百分比） ----

    [Fact]
    public async Task GetStateAsync_ConsoleCookiePresent_FetchesPlanUsageWithCookieHeader()
    {
        const string consoleBody = """{"code":200,"msg":"操作成功","data":{"used_tokens":124801805513,"total_tokens":132000000000}}""";
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, consoleBody);
        });

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "ph-session-value"), CancellationToken.None);

        // 控制台 API：默认 plan-manage 接口 + api-platform_ph 头携带登录 cookie（真 Key 实测 Bearer 不认）
        Assert.NotNull(captured);
        Assert.Equal("/api/v1/tokenPlan/usage", captured!.RequestUri!.AbsolutePath);
        Assert.True(captured.Headers.TryGetValues("api-platform_ph", out var cookie));
        Assert.Equal("ph-session-value", string.Join(",", cookie));

        Assert.NotNull(state);
        Assert.Equal("console_api", state!.Payload["usage_source"]);
        Assert.Equal("94.5", state.Payload["percent"]); // 124801805513/132000000000 自算
        Assert.Equal("94.5%", state.Payload["value_text"]);
        Assert.Equal(0.945, state.Progress!.Value, 3);
        Assert.Contains("已用 1248亿 / 1320亿", state.Summary); // 中文数量级口径
        Assert.Contains("94.5%", state.Summary);
        Assert.Equal(Severity.Warning, state.Severity); // ≥90 快用完提醒，未超限不 Error
        Assert.Equal(LifecycleState.Success, state.Lifecycle);
        Assert.Equal("https://platform.xiaomimimo.com/console/plan-manage", state.DetailUrl);
    }

    [Fact]
    public async Task GetStateAsync_ConsolePercentOnly_KeepsAbsoluteFieldsEmpty()
    {
        // 响应只给百分比时不编绝对数（口径如实）
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, """{"data":{"percentage":95}}"""));

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "ph"), CancellationToken.None);

        Assert.Equal("95", state!.Payload["percent"]);
        Assert.Equal("", state.Payload["used"]);
        Assert.Equal("", state.Payload["total"]);
        Assert.DoesNotContain("已用", state.Summary); // 无绝对数就不摆「已用 X / Y」句式
        Assert.Contains("95%（控制台套餐用量）", state.Summary);
    }

    [Theory]
    [InlineData("""{"used_tokens":124801805513,"total_tokens":132000000000}""", 94.5)] // 裸字段自算（data 包裹剥开）
    [InlineData("""{"data":{"percentage":95,"used":"100","total":"400"}}""", 95)] // 百分比优先 + 字符串数字
    [InlineData("""{"data":{"usedPercent":88}}""", 88)] // 防御键名
    [InlineData("""{"code":200,"data":{"currentValue":30,"quota":100}}""", 30)] // 控制台 usage/currentValue 风格
    public void ParseConsoleUsage_DefensiveShapes(string body, double expectedPercent)
        => Assert.Equal(expectedPercent, MiMoUsageProvider.ParseConsoleUsage(body)!.Percent);

    [Theory]
    [InlineData("""{"code":200,"msg":"操作成功"}""")] // 无任何用量键
    [InlineData("""not json""")]
    public void ParseConsoleUsage_Unrecognized_ReturnsNull(string body)
        => Assert.Null(MiMoUsageProvider.ParseConsoleUsage(body));

    // ---- 控制台 cookie 归一化（2026-10-11 用户问「复制多了也能正确处理吧」→ 整行 Cookie 自动取 api-platform_ph） ----

    [Theory]
    [InlineData("abc+/1==", "abc+/1==")]                                     // 裸值原样
    [InlineData("\"abc+/1==\"", "abc+/1==")]                                 // 裸值带引号剥掉
    [InlineData("a=1; api-platform_ph=\"abc+/1==\"; userId=42", "abc+/1==")] // 整行 Cookie：取目标键（引号剥离）
    [InlineData("a=1; api-platform_ph=abc+/1==", "abc+/1==")]                // 整行无引号
    [InlineData("a=\"x;y\"; api-platform_ph=\"abc+/1==\"", "abc+/1==")]      // 前面值里带分号不干扰定位
    [InlineData("a=1; b=2", "a=1; b=2")]                                     // 无目标键：原样透传（服务端 401 走指引）
    public void NormalizeConsoleCookie_ExtractsPhFromFullLine(string raw, string expected)
        => Assert.Equal(expected, MiMoUsageProvider.NormalizeConsoleCookie(raw));

    // ---- 控制台真实形状（2026-10-11 实抓） ----

    [Fact]
    public void ParseConsoleUsage_RealShape_MonthUsagePrimary()
    {
        var usage = MiMoUsageProvider.ParseConsoleUsage(RealConsoleBody)!;

        Assert.Equal(0.0689, usage.Percent, 3); // used/limit 自算：90912620/132e9 → 0.0689%，非 0-1 比例直读
        Assert.Equal(90912620, usage.Used);
        Assert.Equal(132000000000, usage.Total);
    }

    [Fact]
    public void ParseConsoleUsage_RealShape_FallsBackToUsageBlock()
    {
        const string body = """{"code":0,"data":{"usage":{"percent":0.42,"items":[{"name":"compensation_total_token","used":1,"limit":100,"percent":0.01},{"name":"plan_total_token","used":42,"limit":10000,"percent":0.0042}]}}}""";

        var usage = MiMoUsageProvider.ParseConsoleUsage(body)!;

        Assert.Equal(0.42, usage.Percent, 3); // monthUsage 缺 → usage 块按 name=plan_total_token 取，非首个
        Assert.Equal(42, usage.Used);
        Assert.Equal(10000, usage.Total);
    }

    [Fact]
    public async Task GetStateAsync_RealConsoleShape_CookieRefererAndDisplay()
    {
        var (provider, http) = Faked(HttpStatusCode.OK, RealConsoleBody);

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "ph-session-value"), CancellationToken.None);

        Assert.Equal("console_api", state!.Payload["usage_source"]);
        Assert.True(http.Requests[0].Headers.TryGetValues("api-platform_ph", out var cookie));
        Assert.Equal("ph-session-value", string.Join(",", cookie));
        Assert.True(http.Requests[0].Headers.TryGetValues("Referer", out var referer)); // 实抓请求带来源页
        Assert.Contains("/console/plan-manage", string.Join(",", referer!));

        Assert.Equal("0.1", state.Payload["percent"]); // 0.0689% 显示口径（0.# 一位小数）
        Assert.Equal("0.1%", state.Payload["value_text"]);
        Assert.Equal("90912620", state.Payload["used"]);
        Assert.Equal("132000000000", state.Payload["total"]);
        Assert.Contains("已用 90,912,620 / 1320亿", state.Summary); // 90.9M 未到亿位走千分位（FormatTokens 口径）
        Assert.Contains("0.1%（控制台套餐用量）", state.Summary);
        Assert.Equal(Severity.Success, state.Severity);
    }

    [Fact]
    public async Task GetStateAsync_RealConsoleShape_NearLimitWarns()
    {
        const string body = """{"code":0,"data":{"monthUsage":{"percent":0.95,"items":[{"name":"month_total_token","used":125400000000,"limit":132000000000,"percent":0.95}]}}}""";
        var (provider, _) = Faked(HttpStatusCode.OK, body);

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "ph"), CancellationToken.None);

        Assert.Equal(Severity.Warning, state!.Severity); // 95%：快用完提醒（0-1 比例不得漏判成 0.95%）
        Assert.Equal("95", state.Payload["percent"]);
        Assert.Equal(0.95, state.Progress!.Value, 3);
    }

    [Fact]
    public async Task GetStateAsync_ConsoleUnparseable_ThrowsDegradedWithBody()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, """{"code":200,"msg":"操作成功"}"""));

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "ph"), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health); // 显式失败：键名需按真会话核对，不静默降档
    }

    [Fact]
    public async Task GetStateAsync_ConsoleUnauthorized_SuggestsCookieRefresh()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.Unauthorized, """{"code":401,"loginUrl":"https://account.xiaomi.com/pass/serviceLogin"}"""));

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "expired"), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health);
        // 2026-10-11 修复单：明示「已失效或未录制」+ 重录指引原文（浏览器 → F12 → Cookies → api-platform_ph → 设置重录）
        Assert.Contains("expired or was never recorded", exception.Message);
        Assert.Contains("api-platform_ph", exception.Message);
        Assert.Contains("re-record in Settings", exception.Message);
    }

    [Fact]
    public async Task GetStateAsync_ConsoleCookieWinsOverLocalCounter()
    {
        // 档优先级：控制台真实套餐用量 > 本机计数（用户令：plan-manage 口径替代）
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, """{"data":{"percentage":95}}""");
        });
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["usage_endpoint"] = "https://count.local/mimo/usage",
        });

        var state = await provider.GetStateAsync(Widget(), connection, Ctx("sk-test", consoleCookie: "ph"), CancellationToken.None);

        Assert.Equal("/api/v1/tokenPlan/usage", captured!.RequestUri!.AbsolutePath);
        Assert.Equal("console_api", state!.Payload["usage_source"]);
    }

    [Fact]
    public async Task GetStateAsync_ConsoleOverLimit_ErrorSeverity()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, """{"data":{"percentage":100,"used":132000000000,"total":132000000000}}"""));

        var state = await provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "ph"), CancellationToken.None);

        Assert.Equal(Severity.Error, state!.Severity);
        Assert.Equal(LifecycleState.Failed, state.Lifecycle);
    }

    // ---- 档② LiteLLM 网关记账（2026-10-11 修复单：litellm_spend_url 非空才走，如实只显已用量） ----

    [Theory]
    [InlineData("""[{"spend":1.25,"model":"mimo-v2.5"},{"spend":0.75,"model":"mimo-v2.5"}]""", 2.0)] // 根数组：逐条累计
    [InlineData("""{"response":[{"spend":3.5}]}""", 3.5)] // {"response":[...]} 包裹
    [InlineData("""{"results":[{"spend":0.5},{"spend":2.5}]}""", 3.0)] // {"results":[...]} 包裹
    [InlineData("""{"spend":12.34,"total_tokens":100}""", 12.34)] // summarize 汇总形：对象直接带数值
    public void ParseLitellmSpend_Shapes(string body, decimal expected)
        => Assert.Equal(expected, MiMoUsageProvider.ParseLitellmSpend(body));

    [Theory]
    [InlineData("""not json""")]
    [InlineData("""{"data":[]}""")] // 无 spend 键的数组
    [InlineData("""{"message":"ok"}""")]
    public void ParseLitellmSpend_Unrecognized_ReturnsNull(string body)
        => Assert.Null(MiMoUsageProvider.ParseLitellmSpend(body));

    [Fact]
    public async Task GetStateAsync_LitellmSpend_ArrayBody_SumsWithBearerAndMonthWindow()
    {
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, """{"response":[{"spend":1.25},{"spend":0.75}]}""");
        });
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs",
        });

        var state = await provider.GetStateAsync(Widget(), connection, Ctx("sk-test", litellmKey: "sk-gateway"), CancellationToken.None);

        // 请求形状：GET /spend/logs + 本月起止（openapi 参数名）+ Bearer=网关 key
        Assert.NotNull(captured);
        var query = captured!.RequestUri!.Query;
        var now = DateTimeOffset.UtcNow;
        Assert.Contains("start_date=", query);
        Assert.Contains($"{now:yyyy-MM}-01", query); // 本月 1 日 0 点起（UTC）
        Assert.Contains("end_date=", query);
        Assert.Contains("summarize=true", query);
        Assert.Equal("Bearer", captured.Headers.Authorization?.Scheme);
        Assert.Equal("sk-gateway", captured.Headers.Authorization?.Parameter);

        // 卡面：无额度分母只显已用量（如实，不造）
        Assert.NotNull(state);
        Assert.Equal(Severity.Success, state!.Severity);
        Assert.Equal("litellm", state.Payload["usage_source"]);
        Assert.Equal("month", state.Payload["spend_window"]);
        Assert.Equal("$2.00", state.Payload["value_text"]);
        Assert.Contains("本月已用 $2.00（网关记账）", state.Summary);
    }

    [Fact]
    public async Task GetStateAsync_LitellmSpend_WinsOverLocalCounter()
    {
        // 档序：cookie > litellm > 本机计数（litellm_spend_url 非空即优先于 usage_endpoint）
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, """[{"spend":9.9}]""");
        });
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs",
            ["usage_endpoint"] = "https://count.local/mimo/usage",
        });

        var state = await provider.GetStateAsync(Widget(), connection, Ctx("sk-test"), CancellationToken.None);

        Assert.EndsWith("/spend/logs", captured!.RequestUri!.AbsolutePath);
        Assert.Equal("litellm", state!.Payload["usage_source"]);
    }

    [Fact]
    public async Task GetStateAsync_LitellmSpend_NoKey_BareCallNoAuthHeader()
    {
        // key 未录 = 裸调（本机记账常免鉴权；用户实测无参 400 非 401 = auth 没拦）
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, """{"spend":5}""");
        });
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs?tag=mimo",
        });

        var state = await provider.GetStateAsync(Widget(), connection, Ctx("sk-test"), CancellationToken.None);

        Assert.Null(captured!.Headers.Authorization); // 空 key=裸调
        Assert.Contains("&start_date=", captured.RequestUri!.Query); // 原有 query 用 & 续接不破坏
        Assert.Contains("tag=mimo", captured.RequestUri.Query); // 原参数保留
        Assert.Contains("$5.00", state!.Summary);
    }

    [Fact]
    public async Task GetStateAsync_LitellmNoDbConnection_ExplicitDegraded()
    {
        // 2026-10-11 实证：网关无 DB 时全部 spend 面 400 no_db_connection——按配置缺口明示，不冒充 0
        var (provider, _) = Faked(_ => new FakeHttpResponse(
            HttpStatusCode.BadRequest, """{"error":{"type":"no_db_connection","message":"No connected db."}}"""));
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs",
        });

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), connection, Ctx("sk-test", litellmKey: "sk-gateway"), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health);
        Assert.Equal(UiStrings.Get("conn.err.mimo.gateway_no_db"), exception.Message);
    }

    [Fact]
    public async Task GetStateAsync_LitellmUnauthorized_DegradedWithKeyHint()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(
            HttpStatusCode.Unauthorized, """{"error":{"type":"auth_error"}}"""));
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs",
        });

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), connection, Ctx("sk-test", litellmKey: "bad-key"), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health);
        Assert.Contains("litellm_key_ref", exception.Message); // 指引：核对网关 key 凭据
    }

    [Fact]
    public async Task GetStateAsync_LitellmServerError_Offline()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.InternalServerError, "boom"));
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs",
        });

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), connection, Ctx("sk-test"), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Offline, exception.Health);
    }

    [Fact]
    public async Task GetStateAsync_LitellmUnparseable_ThrowsDegradedWithBody()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, """{"message":"no spend surface"}"""));
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs",
        });

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), connection, Ctx("sk-test"), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health); // 认不出形状显式报，不编数
    }

    // ---- 大数中文口径 ----

    [Theory]
    [InlineData(124801805513, "1248亿")]
    [InlineData(132000000000, "1320亿")]
    [InlineData(99999999, "99,999,999")] // 亿位以下千分位原样
    [InlineData(150000000, "1.5亿")]
    public void FormatTokens_ChineseMagnitude(double value, string expected)
        => Assert.Equal(expected, MiMoUsageProvider.FormatTokens(value));

    [Fact]
    public async Task GetStateAsync_CountShapedUsage_ShowsLocalCalls()
    {
        var usageUrl = "https://count.local/mimo/usage";
        var (provider, http) = Faked(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/usage")
                ? new FakeHttpResponse(HttpStatusCode.OK, """{"total_calls":128,"window_calls":6,"window_minutes":60}""")
                : new FakeHttpResponse(HttpStatusCode.OK, ModelsBody));

        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["usage_endpoint"] = usageUrl,
        });

        var state = await provider.GetStateAsync(Widget(), connection, Ctx("sk-test"), CancellationToken.None);

        Assert.NotNull(state);
        Assert.Contains("本机累计 128 次", state!.Summary);
        Assert.Contains("近60分 6 次", state.Summary);
        Assert.Contains("官方无额度接口", state.Summary); // 数据源注明
        Assert.Equal("128", state.Payload["total_calls"]);
        Assert.Equal("local_count", state.Payload["usage_source"]);
        Assert.Equal(usageUrl, state.Payload["endpoint"]);
    }

    [Theory]
    [InlineData("""{"calls_total": 7}""", 7)] // 防御键名
    [InlineData("""{"data":{"count":3}}""", 3)] // 包裹层剥开
    [InlineData("""{"total_calls":"55"}""", 55)] // 字符串数字
    public void ParseLocalCount_DefensiveKeys(string body, long expected)
        => Assert.Equal(expected, MiMoUsageProvider.ParseLocalCount(body)!.TotalCalls);

    [Theory]
    [InlineData("""{"used": 5, "limit": 10}""")] // 非计数形状
    [InlineData("""not json""")]
    public void ParseLocalCount_Unrecognized_ReturnsNull(string body)
        => Assert.Null(MiMoUsageProvider.ParseLocalCount(body));

    [Fact]
    public async Task GetStateAsync_CustomUsageEndpoint_PercentShape_ShowsPercent()
    {
        var usageUrl = "https://token-plan-cn.xiaomimimo.com/v1/usage/custom";
        var (provider, http) = Faked(request =>
            new FakeHttpResponse(HttpStatusCode.OK, """{"used": 5, "limit": 10}"""));

        var state = await provider.GetStateAsync(
            Widget(),
            Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["usage_endpoint"] = usageUrl }),
            Ctx("sk-test"),
            CancellationToken.None);

        Assert.NotNull(state);
        Assert.Equal("custom_percent", state!.Payload["usage_source"]);
        Assert.Contains(usageUrl, state.Payload["endpoint"]);
        Assert.Contains("50%", state.Payload["value_text"]); // 有可用用量数字就出数，不透传
        Assert.Contains("自定义用量端点", state.Summary);
    }

    // 复现（2026-10-13 用户报「卡面显示最近升级」）：端点返回 status/plan 类无数字 JSON，旧逻辑
    // ToCustomState 原样透传把远端原文印上卡面。新契约：显式 Degraded 写明原因，原文只进诊断信息。
    [Fact]
    public async Task GetStateAsync_CustomUsageEndpoint_UnrecognizedShape_DegradedWithoutCardPassthrough()
    {
        var (provider, http) = Faked(request =>
            new FakeHttpResponse(HttpStatusCode.OK, """{"status": "最近升级", "plan": "pro"}"""));

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(
                Widget(),
                Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["usage_endpoint"] = "https://token-plan-cn.xiaomimimo.com/v1/usage/custom",
                }),
                Ctx("sk-test"),
                CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health);
        Assert.Contains(UiStrings.Get("conn.err.mimo.custom_no_usage_field").Split('{')[0], exception.Message); // 原因写明
        Assert.Contains("最近升级", exception.Message); // 原始响应保留作诊断（只在错误信息，不上卡面）
    }

    [Fact]
    public async Task GetStateAsync_CustomUsageEndpoint_EmptyBody_Degraded()
    {
        var (provider, http) = Faked(request => new FakeHttpResponse(HttpStatusCode.OK, ""));

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(
                Widget(),
                Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["usage_endpoint"] = "https://token-plan-cn.xiaomimimo.com/v1/usage/custom",
                }),
                Ctx("sk-test"),
                CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health); // 空响应也是显式报，不静默
    }

    // ---- 凭据与错误分级 ----

    [Fact]
    public async Task GetStateAsync_MissingKey_ThrowsDegraded()
    {
        var (provider, _) = Faked(HttpStatusCode.OK, ModelsBody);

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), Connection(), Ctx(secret: null), CancellationToken.None));

        Assert.Equal(ConnectionHealthState.Degraded, exception.Health);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ConnectionHealthState.Degraded)]
    [InlineData(HttpStatusCode.Forbidden, ConnectionHealthState.Degraded)]
    [InlineData(HttpStatusCode.NotFound, ConnectionHealthState.Degraded)] // 推理域无 /usage 路由实测 404 → 配置侧可查
    [InlineData(HttpStatusCode.InternalServerError, ConnectionHealthState.Offline)]
    public async Task GetStateAsync_HttpError_HealthFollowsStatusClass(HttpStatusCode status, ConnectionHealthState expected)
    {
        var (provider, _) = Faked(status, "upstream error");

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test"), CancellationToken.None));

        Assert.Equal(expected, exception.Health);
    }

    // ---- 连接测试 ----

    [Fact]
    public async Task ConnectionTest_ValidKey_ReturnsHealthy()
    {
        var http = new FakeHttpMessageHandler();
        http.Enqueue(HttpStatusCode.OK, ModelsBody);
        var provider = new MiMoConnectionProvider(http);

        var health = (await provider.TestAsync(Connection(), Ctx("sk-test"), CancellationToken.None)).Health;

        Assert.Equal(ConnectionHealthState.Healthy, health);
    }

    [Fact]
    public async Task ConnectionTest_InvalidKey_ReturnsDegraded()
    {
        var http = new FakeHttpMessageHandler();
        http.Enqueue(HttpStatusCode.Unauthorized, """{"error":{"message":"invalid key"}}""");
        var provider = new MiMoConnectionProvider(http);

        var health = (await provider.TestAsync(Connection(), Ctx("sk-test"), CancellationToken.None)).Health;

        Assert.Equal(ConnectionHealthState.Degraded, health);
    }

    // ---- 2026-11-09 覆盖率批（codecov partial 分支补测）：各设置/解析分支的未命中臂 ----

    [Fact]
    public void ParseLitellmSpend_ArrayWithoutSpend_ReturnsNull()
    {
        // 数组含对象但无数字 spend → found 恒 false → `found ? sum : null` 的 null 臂
        Assert.Null(MiMoUsageProvider.ParseLitellmSpend("""[{"note":"no-spend-value"}]"""));
    }

    [Fact]
    public void ParseConsoleUsage_PercentOnly_FallsBackToRatio()
    {
        // 无 used/total 块 → percent 回退臂（0-1 比例 ×100）
        var usage = MiMoUsageProvider.ParseConsoleUsage("""{"data":{"percent":0.25}}""");
        Assert.NotNull(usage);
        Assert.Equal(0.25, usage!.Percent, precision: 6); // 该回退臂原样透传 0-1 比例
    }

    [Fact]
    public void ParseConsoleUsage_NoKnownFields_ReturnsNull()
    {
        // 无任何可识别字段 → percent 恒 null → `percent is {} ? ... : null` 的 null 臂
        Assert.Null(MiMoUsageProvider.ParseConsoleUsage("""{"data":{"unrelated":1}}"""));
    }

    [Fact]
    public void ToLocalCountState_WindowPresent_AppendsWindowText()
    {
        var state = MiMoUsageProvider.ToLocalCountState(
            Widget(), Connection(), "http://local/count", new MiMoUsageProvider.MiMoLocalCount(9, WindowCalls: 3, WindowMinutes: 60));
        Assert.Contains("近60分 3 次", state.Summary);
    }

    [Fact]
    public void ToLocalCountState_WindowAbsent_OmitsWindowText()
    {
        // WindowCalls 或 WindowMinutes 任一缺失 → 窗口文本省略（417 的 `is {} && is {}` 假臂）
        var state = MiMoUsageProvider.ToLocalCountState(
            Widget(), Connection(), "http://local/count", new MiMoUsageProvider.MiMoLocalCount(5, WindowCalls: null, WindowMinutes: 60));
        Assert.DoesNotContain("近", state.Summary);
        Assert.DoesNotContain("次}", state.Summary);
    }

    [Fact]
    public void ParseConsoleUsage_BlockItemPercent_FallsBackToItemRatio()
    {
        // 条目无 used/limit 但带 percent → 块内条目 percent 回退（×100）
        var usage = MiMoUsageProvider.ParseConsoleUsage(
            """{"data":{"monthUsage":{"items":[{"name":"month_total_token","percent":0.5}]}}}""");
        Assert.NotNull(usage);
        Assert.Equal(50.0, usage!.Percent, precision: 6);
    }

    [Fact]
    public void ParseConsoleUsage_BlockLevelPercent_FallsBackToBlockRatio()
    {
        // 条目与条目级 percent 皆缺 → 块级 percent 回退（×100）
        var usage = MiMoUsageProvider.ParseConsoleUsage(
            """{"data":{"monthUsage":{"percent":0.25,"items":[{"name":"month_total_token"}]}}}""");
        Assert.NotNull(usage);
        Assert.Equal(25.0, usage!.Percent, precision: 6);
    }

    [Fact]
    public void ParseConsoleUsage_BlockWithNoUsableFields_ReturnsNull()
    {
        // 块与条目均无可识别字段 → percent 恒 null → `percent is {} ? ... : null` 的 null 臂
        Assert.Null(MiMoUsageProvider.ParseConsoleUsage(
            """{"data":{"monthUsage":{"items":[{"name":"month_total_token","note":"x"}]}}}"""));
    }

    [Fact]
    public async Task GetStateAsync_CustomConsoleCredentialRef_UsesCustomSecret()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, RealConsoleBody));
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["console_credential_ref"] = "my:console",
        });
        var secrets = new SecretStoreStub { Secrets = { ["my:console"] = "custom-ph" } };
        var ctx = new ConnectionContext { Secrets = secrets };

        var state = await provider.GetStateAsync(Widget(), connection, ctx, CancellationToken.None);

        Assert.Equal("console_api", state!.Payload["usage_source"]); // 自定义 ref 命中 → 档① 控制台口径
    }

    [Fact]
    public async Task FetchModelsAsync_CustomEndpoint_UsesCustomBase()
    {
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, ModelsBody);
        });
        var connection = new ConnectionConfig
        {
            Id = "mimo-main",
            Type = "mimo",
            CredentialRef = "conn:mimo",
            Endpoint = "https://custom-mimo.example/v1",
            Settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        };

        var catalog = await provider.FetchModelsAsync(connection, Ctx("sk-test"), CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Contains("custom-mimo.example", captured!.RequestUri!.ToString());
        Assert.Equal(2, catalog.Models);
    }

    [Fact]
    public async Task GetStateAsync_CustomConsoleUsageUrl_UsesCustomUrl()
    {
        HttpRequestMessage? captured = null;
        var (provider, _) = Faked(request =>
        {
            captured = request;
            return new FakeHttpResponse(HttpStatusCode.OK, RealConsoleBody);
        });
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["console_usage_url"] = "https://platform.example/api/custom/usage",
        });

        await provider.GetStateAsync(Widget(), connection, Ctx("sk-test", consoleCookie: "ph"), CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Contains("custom/usage", captured!.RequestUri!.ToString());
    }

    [Fact]
    public async Task GetStateAsync_CustomLitellmKeyRef_UsesCustomSecret()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, """{"response":[{"spend":1.5}]}"""));
        var connection = Connection(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["litellm_spend_url"] = "http://127.0.0.1:4000/spend/logs",
            ["litellm_key_ref"] = "my:litellm",
        });
        var secrets = new SecretStoreStub { Secrets = { ["my:litellm"] = "sk-gw" } };
        var ctx = new ConnectionContext { Secrets = secrets };

        var state = await provider.GetStateAsync(Widget(), connection, ctx, CancellationToken.None);

        Assert.Equal(Severity.Success, state!.Severity); // 自定义 ref 命中 → 档② 网关记账
    }

    [Fact]
    public async Task GetStateAsync_ConsoleLongBody_TruncatedMessage()
    {
        var longBody = "\"" + new string('x', 300) + "\"";
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, longBody));

        var exception = await Assert.ThrowsAsync<ConnectionException>(
            () => provider.GetStateAsync(Widget(), Connection(), Ctx("sk-test", consoleCookie: "ph"), CancellationToken.None));

        Assert.Contains(UiStrings.Get("conn.err.mimo.console_no_plan_data").Split('{')[0], exception.Message);
        Assert.True(exception.Message.Length <= UiStrings.Get("conn.err.mimo.console_no_plan_data").Length + 120); // 截断后的消息未超长：模板全长 + Truncate(120) 臂（en 模板更长，上限随语言走）
    }

    [Fact]
    public async Task FetchModelsAsync_NullCredentialRef_UsesDefaultRef()
    {
        var (provider, _) = Faked(_ => new FakeHttpResponse(HttpStatusCode.OK, ModelsBody));
        var secrets = new SecretStoreStub { Secrets = { ["mimo:default"] = "sk-default" } };
        var ctx = new ConnectionContext { Secrets = secrets };

        var catalog = await provider.FetchModelsAsync(Connection(credentialRef: null), ctx, CancellationToken.None);

        Assert.Equal(2, catalog.Models); // 缺省 credentialRef → "mimo:default"
    }

    // ---- 2026-11-09 覆盖率批②（ToLocalCountState / ToCustomPercentState 状态初始化未命中臂） ----

    [Fact]
    public void ToLocalCountState_WindowMinutesAbsent_OmitsWindowAndEmptyPayload()
    {
        // WindowMinutes 缺失而 WindowCalls 有值 → `WindowMinutes is {}` 假臂（417 左操作数短路），
        // 且 payload window_minutes 走 `?.ToString() ?? ""` 的 null 臂——补 417/433 两未命中臂
        var state = MiMoUsageProvider.ToLocalCountState(
            Widget(), Connection(), "http://local/count", new MiMoUsageProvider.MiMoLocalCount(5, WindowCalls: 3, WindowMinutes: null));

        Assert.DoesNotContain("近", state.Summary); // 窗口文本省略（任一窗口字段缺失即不出）
        Assert.Equal("3", state.Payload["window_calls"]); // 有值的窗口仍如实出数
        Assert.Equal("", state.Payload["window_minutes"]); // 缺失窗口字段给空串（null 臂）
    }

    [Fact]
    public void ToCustomPercentState_OverLimit_ErrorAndFailed()
    {
        // Percent ≥ 100 → PlanSeverity Error 臂 + Lifecycle=Failed 臂（severity == Error 真臂）
        var state = MiMoUsageProvider.ToCustomPercentState(
            Widget(), Connection(), "http://custom/usage", new MiMoUsageProvider.MiMoPlanUsage(Used: 120, Total: 100, Percent: 120));

        Assert.Equal(Severity.Error, state.Severity);
        Assert.Equal(LifecycleState.Failed, state.Lifecycle);
        Assert.Equal("120", state.Payload["percent"]); // 0.# 格式无小数点
        Assert.Contains("已用 120 / 100", state.Summary);
    }

    [Fact]
    public void ToCustomPercentState_NearLimit_Warning()
    {
        // 90 ≤ Percent < 100 → PlanSeverity Warning 臂（未超限不 Error）
        var state = MiMoUsageProvider.ToCustomPercentState(
            Widget(), Connection(), "http://custom/usage", new MiMoUsageProvider.MiMoPlanUsage(Used: 95, Total: 100, Percent: 95));

        Assert.Equal(Severity.Warning, state.Severity);
        Assert.Equal(LifecycleState.Success, state.Lifecycle);
    }

    [Fact]
    public void ToCustomPercentState_UsedNull_OmitsAmountText()
    {
        // Used 缺失 → AmountText `Used is {}` 假臂（短路 → 空串文案）+ payload used 的 null 臂
        var state = MiMoUsageProvider.ToCustomPercentState(
            Widget(), Connection(), "http://custom/usage", new MiMoUsageProvider.MiMoPlanUsage(Used: null, Total: 100, Percent: 50));

        Assert.DoesNotContain("已用", state.Summary); // 缺绝对数不摆「已用 X / Y」
        Assert.Equal("", state.Payload["used"]);
        Assert.Equal("100", state.Payload["total"]); // 有值的总量仍如实出数
    }

    [Fact]
    public void ToCustomPercentState_TotalNull_OmitsAmountText()
    {
        // Total 缺失（Used 有值）→ AmountText `Total is {}` 假臂 → 空串文案 + payload total 的 null 臂
        var state = MiMoUsageProvider.ToCustomPercentState(
            Widget(), Connection(), "http://custom/usage", new MiMoUsageProvider.MiMoPlanUsage(Used: 50, Total: null, Percent: 50));

        Assert.DoesNotContain("已用", state.Summary);
        Assert.Equal("50", state.Payload["used"]);
        Assert.Equal("", state.Payload["total"]);
    }
}
