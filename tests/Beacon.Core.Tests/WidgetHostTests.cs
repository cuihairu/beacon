using Beacon.Core.Events;
using Beacon.Core.Abstractions;
using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>B-207 验收：失败→受影响 Widget 转陈旧态（灰灯+Last update），恢复自动复位，任何错误不产生未捕获异常。</summary>
[Collection("UiStrings")]
public sealed class WidgetHostTests : IDisposable
{
    public WidgetHostTests()
    {
        UiStrings.SetLanguage("en"); // 批 2b-1：异常文案按语言解析，钉 en 断言（双语覆盖由门测试承担）
    }

    public void Dispose() => UiStrings.SetLanguage("en"); // 收尾归位（语言是静态全局量）


    private sealed class HostFixture
    {
        public EventBus Bus { get; } = new();
        public InMemoryConfigStore Config { get; } = new();
        public InMemoryCacheStore Cache { get; } = new();
        public FakeClock Clock { get; } = new();
        public FakeWidgetProvider Provider { get; } = new()
        {
            DescriptorValue = new WidgetTypeDescriptor { Type = "test.type" },
        };
        public List<WidgetStateChanged> States { get; } = [];
        public List<ConnectionHealthChanged> Healths { get; } = [];
        private readonly object _gate = new();

        /// <summary>后台刷新循环并发追加事件，轮询断言须用快照枚举（避免 Collection was modified）。</summary>
        public WidgetStateChanged[] StatesSnapshot()
        {
            lock (_gate)
            {
                return [.. States];
            }
        }

        public ConnectionHealthChanged[] HealthsSnapshot()
        {
            lock (_gate)
            {
                return [.. Healths];
            }
        }

        public WidgetHost CreateHost(RefreshScheduler scheduler, IStateStore? stateStore = null)
        {
            Config.ConnectionItems.Add(TestData.Connection());
            Config.WidgetItems.Add(TestData.Widget());
            var host = new WidgetHost(
                Bus, Clock, scheduler, Cache, Config, new InMemorySecretStore(),
                new FakeResolver(new Dictionary<string, IWidgetProvider> { ["test.type"] = Provider }),
                stateStore: stateStore);
            Bus.Subscribe<WidgetStateChanged>(evt =>
            {
                lock (_gate)
                {
                    States.Add(evt);
                }
            });
            Bus.Subscribe<ConnectionHealthChanged>(evt =>
            {
                lock (_gate)
                {
                    Healths.Add(evt);
                }
            });
            return host;
        }
    }

    [Fact]
    public async Task RefreshSuccess_PublishesState_Health_AndCaches()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        var expected = TestData.State(severity: Severity.Warning, summary: "3 PRs");
        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(expected);

        var ok = await host.RefreshWidgetAsync("w-1");

        Assert.True(ok);
        var stateEvent = Assert.Single(fixture.States);
        Assert.Equal(expected, stateEvent.State);
        var health = Assert.Single(fixture.Healths);
        Assert.Equal(ConnectionHealthState.Healthy, health.State);
        Assert.Same(expected, fixture.Cache.LoadStates("conn-1")["w-1"]);
    }

    [Fact]
    public async Task RefreshSuccess_PublishesThroughStore_SnapshotUpdated()
    {
        // 发布点经 StateStore（Phase 1）：总线事件契约不变，快照同步落 Store
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        var expected = TestData.State(severity: Severity.Info, summary: "5 PRs");
        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(expected);

        await host.RefreshWidgetAsync("w-1");

        var stateEvent = Assert.Single(fixture.States);
        Assert.Same(expected, stateEvent.State);
        Assert.Same(expected, store.Get("w-1"));
    }

    [Fact]
    public async Task GetState_ReadsLatestSnapshot_AndClearsOnInvalidation()
    {
        // P3-03 快照-再-订阅口径的第一半：新面打开先读 Host 只读快照，订阅衔接后续；
        // 失效联动后快照即清——删除/停用的组件不再有可被新消费者读出的幽灵状态。
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        Assert.Null(host.GetState("w-1")); // 未刷新前无快照
        Assert.Null(host.GetState("ghost"));
        var expected = TestData.State(severity: Severity.Info, summary: "6 PRs");
        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(expected);

        Assert.True(await host.RefreshWidgetAsync("w-1"));

        Assert.Same(expected, host.GetState("w-1"));

        fixture.Bus.Publish(new WidgetsInvalidated(["w-1"]));

        Assert.Null(host.GetState("w-1"));
    }

    [Fact]
    public async Task RefreshTwice_IdenticalContent_SuppressStore_PublishesOnce()
    {
        // 去重开关在真实管线中的行为面（映射与迁移 §6.2 拍板项的前置取证）
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus, suppressUnchanged: true);
        await using var host = fixture.CreateHost(scheduler, store);
        var state = TestData.State(summary: "same");
        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(state);

        await host.RefreshWidgetAsync("w-1");
        await host.RefreshWidgetAsync("w-1");

        Assert.Single(fixture.States); // 内容未变：第二次不重发
        Assert.Same(state, store.Get("w-1"));
    }

    [Fact]
    public async Task ConnectionException_MarksCachedStateStale_AndPublishesOffline()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        fixture.Cache.SaveState("conn-1", TestData.State(summary: "cached"));
        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("network down", ConnectionHealthState.Offline);

        var ok = await host.RefreshWidgetAsync("w-1");

        Assert.False(ok);
        var health = Assert.Single(fixture.Healths);
        Assert.Equal(ConnectionHealthState.Offline, health.State);
        var state = Assert.Single(fixture.States).State;
        Assert.True(state.IsStale);
        Assert.False(state.ConnectionHealthy);
        Assert.Equal("cached", state.Summary); // 显示 Last update，不甩异常
    }

    [Fact]
    public async Task ConnectionException_CachedSuccess_EscalatesSeverityToWarning()
    {
        // 连接降级兜底（builtin.connection-degraded）依赖 severity ≥ Warning：
        // 缓存命中路径若沿用 Success，「有数据后断网」的真降级永不开火（CI 场景 F 实证）
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        fixture.Cache.SaveState("conn-1", TestData.State(severity: Severity.Success, summary: "cached"));
        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("network down", ConnectionHealthState.Offline);

        await host.RefreshWidgetAsync("w-1");

        var state = Assert.Single(fixture.States).State;
        Assert.True(state.IsStale);
        Assert.False(state.ConnectionHealthy);
        Assert.Equal(Severity.Warning, state.Severity); // 抬到 Warning，通知规则可开火
        Assert.Equal("cached", state.Summary);
    }

    [Fact]
    public async Task ConnectionException_CachedError_SeverityPreserved()
    {
        // 已是 Warning 以上的缓存只陈旧不降级也不升级
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        fixture.Cache.SaveState("conn-1", TestData.State(severity: Severity.Error, summary: "cached"));
        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("network down", ConnectionHealthState.Offline);

        await host.RefreshWidgetAsync("w-1");

        var state = Assert.Single(fixture.States).State;
        Assert.True(state.IsStale);
        Assert.Equal(Severity.Error, state.Severity);
    }

    [Fact]
    public async Task OfflineThenRecovery_StaleAnnotationPreserved_FreshReplaces()
    {
        // B-206 全周期：断网 → 陈旧态重发布（Last update = 原 FetchedAt 不丢）→ 恢复 → 自动刷新清标注
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        var cached = TestData.State(severity: Severity.Info, summary: "cached"); // FetchedAt=2026-01-01T00:00:00Z
        fixture.Cache.SaveState("conn-1", cached);
        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("network down", ConnectionHealthState.Offline);

        await host.RefreshWidgetAsync("w-1");

        var stale = Assert.Single(fixture.States).State;
        Assert.True(stale.IsStale);
        Assert.False(stale.ConnectionHealthy);
        Assert.Equal(cached.FetchedAt, stale.FetchedAt); // 标注 Last update 用原值，不刷新成失败时刻
        Assert.Equal("cached", stale.Summary);

        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(TestData.State(summary: "fresh"));
        var ok = await host.RefreshWidgetAsync("w-1");

        Assert.True(ok);
        var fresh = fixture.States[^1].State;
        Assert.False(fresh.IsStale);
        Assert.True(fresh.ConnectionHealthy);
        Assert.Equal("fresh", fresh.Summary);
        Assert.Equal("fresh", fixture.Cache.LoadStates("conn-1")["w-1"].Summary); // 缓存同步替换
    }

    [Fact]
    public async Task ConnectionException_NoCache_PublishesSyntheticWarning()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("down", ConnectionHealthState.Offline);

        await host.RefreshWidgetAsync("w-1");

        var state = Assert.Single(fixture.States).State;
        Assert.Equal(Severity.Warning, state.Severity);
        Assert.Equal(string.Format(UiStrings.Get("widget.fetch.failed"), "down"), state.Summary); // 首错直显（原 "Unable to refresh" 零信息）
        Assert.True(state.IsStale);
    }

    [Fact]
    public async Task UnauthorizedException_PublishesUnauthorizedHealth()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("bad token", ConnectionHealthState.Unauthorized);

        await host.RefreshWidgetAsync("w-1");

        Assert.Equal(ConnectionHealthState.Unauthorized, Assert.Single(fixture.Healths).State);
    }

    [Fact]
    public async Task UnexpectedError_PublishesDegradedHealth_NoCrash()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        fixture.Provider.Handler = (_, _, _, _) => throw new InvalidOperationException("bug");

        var ok = await host.RefreshWidgetAsync("w-1");

        Assert.False(ok);
        Assert.Equal(ConnectionHealthState.Degraded, Assert.Single(fixture.Healths).State);
        Assert.True(Assert.Single(fixture.States).State.IsStale);
    }

    [Fact]
    public async Task NullState_ConditionalNotModified_SkipsPublishAndCache()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        fixture.Cache.SaveState("conn-1", TestData.State(summary: "previous"));
        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(null); // ETag 304

        var ok = await host.RefreshWidgetAsync("w-1");

        Assert.True(ok);
        Assert.Empty(fixture.States); // 未重发
        Assert.Equal("previous", fixture.Cache.LoadStates("conn-1")["w-1"].Summary); // 缓存未重写
        Assert.Equal(ConnectionHealthState.Healthy, Assert.Single(fixture.Healths).State);
    }

    [Fact]
    public async Task MissingWidgetOrProvider_SkipsSilently()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);

        Assert.True(await host.RefreshWidgetAsync("ghost"));       // 配置里不存在
        fixture.Config.WidgetItems.Clear();
        Assert.True(await host.RefreshWidgetAsync("w-1"));         // provider 未注册

        Assert.Empty(fixture.States);
        Assert.Empty(fixture.Healths);
    }

    [Fact]
    public async Task GroupAllFail_TriggersBackoff_HealthDeduped_RecoveryResets()
    {
        var delayer = new FakeDelayer();
        var fixture = new HostFixture();
        fixture.Config.WidgetItems.Add(TestData.Widget("w-2")); // 同连接同 tier → 同组
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromSeconds(1), JitterFraction: 0),
            delayer.Delay,
            randomSeed: 42);
        await using var host = fixture.CreateHost(scheduler);
        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("down", ConnectionHealthState.Offline);

        host.Start(); // 启动即 kick → 第一轮立刻执行
        await Poll.UntilAsync(() => fixture.HealthsSnapshot().Any(h => h.State == ConnectionHealthState.Offline)
                                     && delayer.Calls.Count >= 2);

        // 两个 widget 同连接失败 → Offline 健康事件按连接去重，只发一次
        Assert.Single(fixture.HealthsSnapshot());
        // 整组失败 → 调度器进入退避 ×2
        Assert.Equal(TimeSpan.FromSeconds(2), delayer.Calls[1].Requested);

        fixture.Provider.Handler = null; // 恢复
        delayer.Calls[1].Complete();
        await Poll.UntilAsync(() => fixture.HealthsSnapshot().Any(h => h.State == ConnectionHealthState.Healthy));

        var healthy = Assert.Single(fixture.HealthsSnapshot(), h => h.State == ConnectionHealthState.Healthy);
        Assert.Equal("conn-1", healthy.ConnectionId);
        // 成功复位 → 下一轮回到基础周期
        await Poll.UntilAsync(() => delayer.Calls.Count >= 3);
        Assert.Equal(TimeSpan.FromSeconds(1), delayer.Calls[2].Requested);
    }

    [Fact]
    public async Task GroupAllSkipped_TriggersBackoff()
    {
        // P1 审核修复（WidgetHost.OnGroupRefreshAsync）：缺配置/缺 provider/连接停用三种 skip 此前
        // 一律算成功，全组跳过时 failures==0 → 组循环按常规档全速空转刷警告日志；修复后全组跳过
        // 同样抛给调度器退避一档（连接恢复/配置修复仍由 kick 与注册重建兜住）。
        var delayer = new FakeDelayer();
        var fixture = new HostFixture();
        fixture.Config.ConnectionItems.Clear();
        fixture.Config.ConnectionItems.Add(new ConnectionConfig { Id = "conn-1", Type = "github", Enabled = false }); // 停用 → 唯一组件跳过
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromSeconds(1), JitterFraction: 0),
            delayer.Delay,
            randomSeed: 42);
        await using var host = fixture.CreateHost(scheduler);

        host.Start(); // kick 首轮 → 回调全组跳过 → 抛 → 组退避 ×2

        await Poll.UntilAsync(() => delayer.Calls.Count >= 2);
        Assert.Equal(TimeSpan.FromSeconds(2), delayer.Calls[1].Requested); // 1s 基档退避 ×2

        Assert.True(await host.RefreshWidgetAsync("w-1")); // 手动刷新口径不变：跳过不算失败
    }

    [Fact]
    public async Task KickConnection_WakesSkipBackedOffGroup_BeforeBackoffExpires()
    {
        // nightly 场景 AB2 红（run 43134760840）根修（WidgetHost.KickConnection）：停用期间组按
        // skip 退避越睡越久，复订只翻 enabled 标志——组循环仍睡满当前退避段（实证 60s），恢复刷新
        // 溢出判据窗。复订须 kick 打断退避等待：刷新落在段到期前，成功后节奏自然复位。
        var delayer = new FakeDelayer();
        var fixture = new HostFixture();
        fixture.Config.ConnectionItems.Clear();
        fixture.Config.ConnectionItems.Add(new ConnectionConfig { Id = "conn-1", Type = "github", Enabled = false }); // 停用 → 全组跳过
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromSeconds(1), JitterFraction: 0),
            delayer.Delay,
            randomSeed: 42);
        await using var host = fixture.CreateHost(scheduler);

        host.Start(); // kick 首轮 → 全组跳过 → 退避 ×2
        await Poll.UntilAsync(() => delayer.Calls.Count >= 2);
        Assert.Equal(TimeSpan.FromSeconds(2), delayer.Calls[1].Requested); // 1s 基档退避 ×2（skip 已发生）
        Assert.False(delayer.Calls[1].IsCompleted); // 退避段挂起（FakeDelayer 不自然放行）

        fixture.Config.ConnectionItems[0] = new ConnectionConfig { Id = "conn-1", Type = "github", Enabled = true }; // 复订
        host.KickConnection("conn-1");

        // 恢复刷新落在退避段到期前——段永不 Complete 也能刷成（无 kick 时此处 Poll 必超时红）
        await Poll.UntilAsync(() => fixture.HealthsSnapshot().Any(h => h.State == ConnectionHealthState.Healthy));
        Assert.False(delayer.Calls[1].IsCompleted); // 段被打断而非自然到期
    }

    [Fact]
    public async Task KickConnection_BeforeRegistration_PreservesWakeThroughReload()
    {
        // Codex 2026-11-12 收敛（WidgetHost 重建竞争）：kick 落在注册真空期（Clear→重注册窗口，
        // 或宿主尚未启动）被调度器静默丢掉。KickConnection 对未投递 kick 记账、注册重建后补放——
        // 唤醒意图穿越重建时序。本测宿主未启动先 kick（丢失），Reload 重建后必须立即首拉；
        // 档位 1h + 负验门（FakeDelayer TCS 永不放行）：无补放时 Poll 必超时红。
        var delayer = new FakeDelayer();
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromHours(1), JitterFraction: 0),
            delayer.Delay, randomSeed: 42);
        await using var host = fixture.CreateHost(scheduler);

        host.KickConnection("conn-1"); // 未注册：投递失败 → 记 pending
        host.Reload(Array.Empty<string>()); // 空 kickIds = 无直取批，首拉只能来自补放的 kick

        await Poll.UntilAsync(() => fixture.HealthsSnapshot().Any(h => h.State == ConnectionHealthState.Healthy));
        Assert.False(delayer.Calls[0].IsCompleted); // 首拉由 kick 唤醒，非自然到期（1h 未到）
    }

    [Fact]
    public async Task RefreshCompletingAfterWidgetDeleted_DropsLateResult()
    {
        // P1-01 晚到保护：取数 await 期间组件被删——缓存/状态/健康一律不写回（幽灵快照不得复活）
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        var expected = TestData.State(severity: Severity.Info, summary: "late arrival");
        var release = new TaskCompletionSource();
        fixture.Provider.Handler = async (_, _, _, _) =>
        {
            await release.Task;
            return (WidgetState?)expected;
        };

        var refresh = host.RefreshWidgetAsync("w-1"); // 停在 Provider await：模拟在途拉取
        fixture.Config.WidgetItems.RemoveAll(w => w.Id == "w-1");
        release.SetResult();
        var ok = await refresh;

        Assert.True(ok); // 跳过不当作失败（组退避不受牵连）
        Assert.Null(store.Get("w-1"));
        Assert.Empty(fixture.Cache.LoadStates("conn-1"));
        Assert.Empty(fixture.StatesSnapshot());
        Assert.Empty(fixture.HealthsSnapshot());
    }

    [Fact]
    public async Task RefreshCompletingAfterConnectionDeleted_DropsLateResult()
    {
        // P1-01 晚到保护（连接消失分支）：同上，故障路径的陈旧重发布也不得复活
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        var release = new TaskCompletionSource();
        fixture.Provider.Handler = async (_, _, _, _) =>
        {
            await release.Task;
            throw new ConnectionException("late failure", ConnectionHealthState.Offline);
        };

        var refresh = host.RefreshWidgetAsync("w-1");
        fixture.Config.ConnectionItems.Clear();
        release.SetResult();
        var ok = await refresh;

        Assert.True(ok);
        Assert.Null(store.Get("w-1"));
        Assert.Empty(fixture.StatesSnapshot());
        Assert.Empty(fixture.HealthsSnapshot());
    }

    [Fact]
    public async Task RefreshCompletingAfterConnectionDisabled_DropsLateResult()
    {
        // P1-01 晚到保护（停用分支）：Enabled=false 的连接晚到结果不写回（SetConnectionTypeEnabled 同型）
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        var expected = TestData.State(severity: Severity.Info, summary: "late arrival");
        var release = new TaskCompletionSource();
        fixture.Provider.Handler = async (_, _, _, _) =>
        {
            await release.Task;
            return (WidgetState?)expected;
        };

        var refresh = host.RefreshWidgetAsync("w-1");
        fixture.Config.ConnectionItems[0] = new ConnectionConfig
        {
            Id = "conn-1",
            Type = "github",
            Endpoint = "https://example.invalid",
            Enabled = false,
        };
        release.SetResult();
        var ok = await refresh;

        Assert.True(ok);
        Assert.Null(store.Get("w-1"));
        Assert.Empty(fixture.StatesSnapshot());
    }

    [Fact]
    public async Task WidgetsInvalidated_ClearsStoreSnapshot()
    {
        // P1-01 接线：删除/停用发布的 WidgetsInvalidated 同步清 Store（原先仅聚合器/面板订阅）
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(TestData.State());
        await host.RefreshWidgetAsync("w-1");
        Assert.NotNull(store.Get("w-1"));

        fixture.Bus.Publish(new WidgetsInvalidated(["w-1"]));

        Assert.Null(store.Get("w-1"));
    }

    [Fact]
    public async Task NullStateAfterFailure_LiftsStaleFlags_ContentFrozen()
    {
        // P1-01 新鲜度恢复：失败落陈旧视图后 304（未变化）——连接已健康，灰显必须抬起且内容全冻结
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        var fresh = TestData.State(severity: Severity.Success, summary: "3 PRs");
        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(fresh);
        await host.RefreshWidgetAsync("w-1");

        fixture.Provider.Handler = (_, _, _, _) =>
            throw new ConnectionException("down", ConnectionHealthState.Offline);
        await host.RefreshWidgetAsync("w-1");
        Assert.True(store.Get("w-1")!.IsStale); // 前置：失败确实落下陈旧视图

        fixture.Provider.Handler = (_, _, _, _) => Task.FromResult<WidgetState?>(null); // 304：未变化
        var before = fixture.StatesSnapshot().Length;
        await host.RefreshWidgetAsync("w-1");

        var recovered = store.Get("w-1")!;
        Assert.False(recovered.IsStale);
        Assert.True(recovered.ConnectionHealthy);
        Assert.Equal(fresh.FetchedAt, recovered.FetchedAt);        // 内容冻结：恢复不刷时间戳
        Assert.Equal(fresh.Summary, recovered.Summary);
        Assert.Equal(Severity.Success, recovered.Severity);        // 失败期的 Warning 抬升一并复位
        Assert.Equal(before + 1, fixture.StatesSnapshot().Length); // 健康翻转穿过去重发布一次
    }

    [Fact]
    public async Task Start_HydratesStoreFromCache_OfflineShowsOldState()
    {
        // P1-01 启动水合：磁盘缓存 → Store 先于首轮拉取——离线启动不等网络即亮旧数据与时间
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        var cachedState = TestData.State(severity: Severity.Warning, summary: "cached PRs");
        fixture.Cache.SaveState("conn-1", cachedState);
        var block = new TaskCompletionSource(); // 首轮拉取悬停：水合断言不受后台刷新竞态干扰
        fixture.Provider.Handler = async (_, _, _, _) =>
        {
            await block.Task;
            return (WidgetState?)null;
        };

        host.Start();
        try
        {
            var hydrated = store.Get("w-1");
            Assert.NotNull(hydrated);
            Assert.True(hydrated!.IsStale); // 旧数据诚实标陈旧（灰显 + Last update 时间可见）
            Assert.Equal("cached PRs", hydrated.Summary);
            Assert.Equal(cachedState.FetchedAt, hydrated.FetchedAt);
        }
        finally
        {
            block.SetResult();
        }
    }

    [Fact]
    public async Task Start_WithoutCache_LeavesStoreEmpty()
    {
        // 水合只补缓存已有的组件：净态启动不造空壳状态（首拉前 tile 空白属既有契约）
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        var block = new TaskCompletionSource();
        fixture.Provider.Handler = async (_, _, _, _) =>
        {
            await block.Task;
            return (WidgetState?)null;
        };

        host.Start();
        try
        {
            Assert.Null(store.Get("w-1"));
        }
        finally
        {
            block.SetResult();
        }
    }

    [Fact]
    public async Task ReloadRegistrations_RebuildsRegistrationsWithoutFetching()
    {
        // P3-02 分流：展示面保存（布局/颜色/密度/树）走 ReloadRegistrations——不 kick 不取数
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromHours(1), JitterFraction: 0),
            randomSeed: 42);
        await using var host = fixture.CreateHost(scheduler, new StateStore(fixture.Bus));
        var calls = 0;
        fixture.Provider.Handler = (_, _, _, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult<WidgetState?>(TestData.State());
        };

        host.Start();
        await Poll.UntilAsync(() => Volatile.Read(ref calls) >= 1); // 启动首拉落位
        var before = Volatile.Read(ref calls);

        host.ReloadRegistrations();
        await Task.Delay(200); // 静默窗口：展示面重建不产生任何额外请求

        Assert.Equal(before, Volatile.Read(ref calls));
    }

    [Fact]
    public async Task Reload_DoesNotRestompFreshStatesFromCache()
    {
        // 启动水合的回归闸：Reload（设置增删路径）只重建注册+重拉，不把缓存陈旧视图盖回 Store
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromHours(1), JitterFraction: 0),
            randomSeed: 42);
        var store = new StateStore(fixture.Bus);
        await using var host = fixture.CreateHost(scheduler, store);
        fixture.Cache.SaveState("conn-1", TestData.State(severity: Severity.Warning, summary: "cached old"));
        var fresh = TestData.State(severity: Severity.Info, summary: "fresh now");
        var first = true;
        var gate = new TaskCompletionSource();
        fixture.Provider.Handler = async (_, _, _, _) =>
        {
            if (first)
            {
                first = false;
                return fresh; // 首拉：新鲜态落位
            }
            await gate.Task; // Reload 后的重拉悬停：冻结「重拉未落地」窗口
            return fresh;
        };

        host.Start();
        await Poll.UntilAsync(() => store.Get("w-1") is { IsStale: false });

        host.Reload(); // 若误水合，此刻缓存陈旧视图已同步盖进 Store，断言当场红
        var afterReload = store.Get("w-1")!;
        Assert.False(afterReload.IsStale);
        Assert.Equal("fresh now", afterReload.Summary);
        gate.SetResult();
    }

    [Fact]
    public async Task Reload_WithKickIds_FetchesOnlyAffectedWidgets()
    {
        // P3-02 受影响注册：改谁拉谁——无关组件零请求（旧 KickAll 全量 + 调用方再显式拉的目标双请求根因）
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromHours(1), JitterFraction: 0),
            randomSeed: 42);
        await using var host = fixture.CreateHost(scheduler, new StateStore(fixture.Bus));
        fixture.Config.ConnectionItems.Add(TestData.Connection("conn-2"));
        fixture.Config.WidgetItems.Add(TestData.Widget(id: "w-2", connectionId: "conn-2"));
        var fetched = new List<string>();
        fixture.Provider.Handler = (widget, _, _, _) =>
        {
            lock (fetched)
            {
                fetched.Add(widget.Id);
            }
            return Task.FromResult<WidgetState?>(TestData.State(
                widgetId: widget.Id, widgetType: widget.Type, connectionId: widget.ConnectionId));
        };

        host.Reload(["w-1"]); // 不 Start：隔离 Reload 自身行为（Start 另有启动首拉）
        await Poll.UntilAsync(() =>
        {
            lock (fetched)
            {
                return fetched.Count >= 1;
            }
        });
        await Task.Delay(200); // 静默窗口：确认无关组件（w-2）确实零请求

        lock (fetched)
        {
            Assert.Equal(["w-1"], fetched);
        }
    }

    [Fact]
    public async Task Reload_WithoutKickIds_FetchesEachWidgetOnce()
    {
        // 全量口径（null）：每组件恰一次——旧实现 KickAll 全量叠加调用方显式全量拉 = 每组件两次
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler(
            _ => new RefreshTierPolicy(TimeSpan.FromHours(1), JitterFraction: 0),
            randomSeed: 42);
        await using var host = fixture.CreateHost(scheduler, new StateStore(fixture.Bus));
        fixture.Config.ConnectionItems.Add(TestData.Connection("conn-2"));
        fixture.Config.WidgetItems.Add(TestData.Widget(id: "w-2", connectionId: "conn-2"));
        var calls = 0;
        fixture.Provider.Handler = (_, _, _, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult<WidgetState?>(TestData.State());
        };

        host.Reload();
        await Poll.UntilAsync(() => Volatile.Read(ref calls) >= 2);
        await Task.Delay(200); // 静默窗口：不出现第三笔（无双请求）

        Assert.Equal(2, Volatile.Read(ref calls));
    }

    // ---- 动作后刷源（P5-02：请求接受 ≠ 远端终态） ----

    [Fact]
    public async Task ActionExecuted_WithSourceWidget_TriggersSourceRefresh()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        var fetched = new TaskCompletionSource();
        fixture.Provider.Handler = (_, _, _, _) =>
        {
            fetched.TrySetResult();
            return Task.FromResult<WidgetState?>(TestData.State());
        };

        fixture.Bus.Publish(new ActionExecuted(
            new ActionResult("a-1", true, "已触发 repo/wf@main", null, DateTimeOffset.UtcNow) { SourceWidgetId = "w-1" }));

        var done = await Task.WhenAny(fetched.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        Assert.Same(fetched.Task, done); // 动作结算即拉来源：已接受→运行中→终态由权威状态驱动
    }

    [Fact]
    public async Task ActionExecuted_WithoutSourceOrDeadWidget_NoFetch()
    {
        var fixture = new HostFixture();
        await using var scheduler = new RefreshScheduler();
        await using var host = fixture.CreateHost(scheduler);
        var calls = 0;
        fixture.Provider.Handler = (_, _, _, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult<WidgetState?>(TestData.State());
        };

        fixture.Bus.Publish(new ActionExecuted(
            new ActionResult("a-1", true, "无来源动作", null, DateTimeOffset.UtcNow))); // 无 SourceWidgetId
        fixture.Bus.Publish(new ActionExecuted(
            new ActionResult("a-1", true, "来源已删", null, DateTimeOffset.UtcNow) { SourceWidgetId = "w-gone" })); // 已不在配置

        Assert.Equal(0, Volatile.Read(ref calls)); // 不猜测、不复活：无来源/幽灵来源都不取数
    }
}
