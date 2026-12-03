namespace Beacon.Core.Services;

/// <summary>
/// Provider 能力声明（P1-4）：把每个 provider「能读到什么 / 要什么凭据 / 有哪些降级档」收敛为
/// 语言无关的稳定 token 单源，UI 文案由 token 派生（UiStrings.Capability* + Get("capability.*")）。
/// 此前 provider.reads.* / provider.empty.* / nav.module.*.subtitle 三处长句各自维护能力宣称，
/// 与 Connections 侧描述符互相漂移；此处登记过的 provider 一律走派生，未登记者仍退原句。
/// 纯数据、无 IO、不引用 Connections（Core 单向依赖）：描述性能力用稳定键映射声明，
/// 由 Beacon.Connections.Tests 的 ProviderCapabilityConsistencyTests 钉住与真实描述符的对齐。
/// </summary>
public sealed record ProviderCapabilities
{
    /// <summary>该 provider 的规范组件类型（WidgetConfig.Type 之一，也是动作/分类查询的入参）。</summary>
    public required string Type { get; init; }

    /// <summary>语言无关前缀（Type.Split('.')[0]）；settings 模块键与数据来源键同值。</summary>
    public string Prefix => Type.Split('.')[0];

    /// <summary>能读到的数据能力 token（经 UiStrings.CapabilityReads 取短句）。</summary>
    public required IReadOnlyList<string> ReadsTokens { get; init; }

    /// <summary>凭据种类 token：api-key / console-cookie / local-files / none。</summary>
    public required string CredentialKind { get; init; }

    /// <summary>是否需要建连接（false = 本地读文件，空态句用「无需连接配置」）。</summary>
    public required bool NeedsConnection { get; init; }

    /// <summary>降级链 token（经 UiStrings.CapabilityFallback 取短句）；仅 mimo/qwen 四档，其余空。</summary>
    public required IReadOnlyList<string> FallbackTiers { get; init; }

    /// <summary>类型级数据能力（DisplayTemplateKinds 封闭词表，与 WidgetTypeDescriptor.DataKinds 同口径）。</summary>
    public required IReadOnlySet<string> DataKinds { get; init; }

    /// <summary>动作能力：直接引用 WidgetActionCatalog 单源，不复制其逻辑。</summary>
    public WidgetActionCapability Actions => WidgetActionCatalog.Of(Type);

    /// <summary>组件中心类别：直接引用 ComponentCenterCatalog 单源。</summary>
    public string Category => ComponentCenterCatalog.CategoryOf(Type);

    /// <summary>看板来源稳定键：直接引用 QuickPanelFilter 单源。</summary>
    public string SourceKey => QuickPanelFilter.SourceKey(Type);

    public bool HasFallback => FallbackTiers.Count > 0;

    /// <summary>能力短句 = ReadsTokens + CredentialKind + FallbackTiers 对应短句拼接。</summary>
    public string Describe()
    {
        var parts = new List<string>(ReadsTokens.Select(UiStrings.CapabilityReads));
        parts.Add(UiStrings.CapabilityVia + UiStrings.CapabilityCredential(CredentialKind));
        if (HasFallback)
        {
            parts.AddRange(FallbackTiers.Select(UiStrings.CapabilityFallback));
        }
        return UiStrings.CapabilityLeadReads + string.Join(UiStrings.CapabilitySep, parts);
    }

    /// <summary>空态句 = 是否需要连接 + 凭据种类短句。</summary>
    public string DescribeEmpty()
    {
        var lead = NeedsConnection ? UiStrings.CapabilityLeadEmptyConnected : UiStrings.CapabilityLeadEmptyLocal;
        return lead + UiStrings.CapabilityCredential(CredentialKind);
    }

    /// <summary>导航副标题 = 前两个 ReadsTokens + 首个降级档（短句，不重复整条链）。</summary>
    public string DescribeSubtitle()
    {
        var parts = ReadsTokens.Take(2).Select(UiStrings.CapabilityReads).ToList();
        if (HasFallback)
        {
            parts.Add(UiStrings.CapabilityFallback(FallbackTiers[0]));
        }
        return string.Join(UiStrings.CapabilitySep, parts);
    }

    // —— 静态目录（稳定键映射；核心不引用 Connections）——

    private static readonly ProviderCapabilities[] Providers =
    [
        Make("github.actions.runs", "api-key", true, ["pull-requests", "actions-runs"], [], DisplayTemplateKinds.StatusOnly),
        Make("jenkins.build", "api-key", true, ["build-status"], [], DisplayTemplateKinds.StatusOnly),
        Make("herald.incidents", "api-key", true, ["events", "private-feed-token"], [], DisplayTemplateKinds.StatusOnly),
        Make("http.status", "none", true, ["status", "quota"], [], DisplayTemplateKinds.StatusOnly),
        Make("machine.local", "local-files", false, ["local-resources"], [], DisplayTemplateKinds.WindowsOnly),
        Make("claude.usage", "local-files", false, ["local"], [], DisplayTemplateKinds.StatusOnly),
        Make("codex.usage", "local-files", false, ["local"], [], DisplayTemplateKinds.StatusOnly),
        Make("ark.usage", "api-key", true, ["quota", "windows"], [], DisplayTemplateKinds.ProgressAndWindows),
        Make("bigmodel.usage", "api-key", true, ["quota", "windows"], [], DisplayTemplateKinds.ProgressAndWindows),
        Make("kimi.coding", "api-key", true, ["plan-windows", "key-or-cookie"], [], DisplayTemplateKinds.ProgressAndWindows),
        Make("moonshot.balance", "api-key", true, ["balance"], [], DisplayTemplateKinds.AmountOnly),
        Make("deepseek.balance", "api-key", true, ["balance"], [], DisplayTemplateKinds.AmountOnly),
        Make("mimo.usage", "console-cookie", true, ["usage", "model-catalog"],
            ["console-api", "litellm-gateway", "local-counter", "model-catalog"], DisplayTemplateKinds.ProgressOnly),
        Make("qwen.usage", "api-key", true, ["token-plan", "exhaustion-only", "model-catalog"],
            ["official-api", "custom-endpoint", "quota-probe", "model-catalog"], DisplayTemplateKinds.ProgressOnly),
        Make("sensenova.tokenplan", "api-key", true, ["credits"], [], DisplayTemplateKinds.ProgressOnly),
        Make("copilot.usage", "api-key", true, ["quota", "premium-requests"], [], DisplayTemplateKinds.WindowsOnly),
        Make("opencode.usage", "api-key", true, ["budgets", "usage"], [], DisplayTemplateKinds.ProgressOnly),
    ];

    /// <summary>
    /// 同一 provider 下的其他组件类型 → 规范前缀 + 可选的 DataKinds 覆盖。
    /// 大部分别名能力与规范类型一致；但 http.quota/machine.net/machine.git 的类型级数据能力
    /// 与同前缀规范类型不同（详见下），必须显式覆盖，不能盲目共用同一个 capability 对象——
    /// 否则 Find(alias).Type 自报成规范类型、DataKinds 也与真实描述符漂移。
    /// </summary>
    private static readonly (string Alias, string Prefix, IReadOnlySet<string>? DataKinds)[] Aliases =
    [
        ("github.pull_requests", "github", null),
        ("herald.feed", "herald", null), ("herald.deliveries", "herald", null),
        ("http.quota", "http", DisplayTemplateKinds.ProgressOnly),   // http.status=StatusOnly；quota 真产百分比
        ("machine.net", "machine", DisplayTemplateKinds.StatusOnly), // machine.local=WindowsOnly；net 是状态读数
        ("machine.git", "machine", DisplayTemplateKinds.StatusOnly), // machine.local=WindowsOnly；git 是仓库状态
    ];

    private static readonly Dictionary<string, ProviderCapabilities> ByKey = BuildIndex();

    private static ProviderCapabilities Make(
        string type,
        string credential,
        bool needsConnection,
        string[] reads,
        string[] fallback,
        IReadOnlySet<string> dataKinds)
        => new()
        {
            Type = type,
            CredentialKind = credential,
            NeedsConnection = needsConnection,
            ReadsTokens = reads,
            FallbackTiers = fallback,
            DataKinds = dataKinds,
        };

    private static Dictionary<string, ProviderCapabilities> BuildIndex()
    {
        var map = new Dictionary<string, ProviderCapabilities>(StringComparer.Ordinal);
        foreach (var capability in Providers)
        {
            map[capability.Prefix] = capability;
            map[capability.Type] = capability;
        }
        foreach (var (alias, prefix, dataKinds) in Aliases)
        {
            // 生成独立副本：Type 自报为别名自身（Prefix 仍由 Type 派生，与规范同前缀）；
            // DataKinds 有覆盖则用覆盖值，否则沿用规范类型。禁止直接 map[alias]=map[prefix]
            // 共享同一对象——那会让 Find(alias).Type 自报规范类型并掩盖能力差异。
            var canonical = map[prefix];
            map[alias] = canonical with
            {
                Type = alias,
                DataKinds = dataKinds ?? canonical.DataKinds,
            };
        }
        return map;
    }

    /// <summary>全部登记项（表驱动单测/一致性测试用）。</summary>
    public static IReadOnlyCollection<ProviderCapabilities> All => Providers;

    /// <summary>前缀或完整组件类型 → 能力；未登记返回 null（调用方退原句）。</summary>
    public static ProviderCapabilities? Find(string typeOrPrefix)
        => typeOrPrefix is not null && ByKey.TryGetValue(typeOrPrefix, out var capability) ? capability : null;

    /// <summary>前缀或完整组件类型 → 能力；未登记抛（测试/必登记场景用）。</summary>
    public static ProviderCapabilities Of(string typeOrPrefix)
        => Find(typeOrPrefix) ?? throw new ArgumentException($"Unknown provider capability key: {typeOrPrefix}", nameof(typeOrPrefix));
}
