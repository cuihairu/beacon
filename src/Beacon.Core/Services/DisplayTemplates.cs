using Beacon.Core.Models;

namespace Beacon.Core.Services;

/// <summary>数据能力词表（类型级稳定声明，评审 P1 语义描述；SET-UX-05 扩为四词）：
/// "progress" 主值百分比（state.Progress）、"windows" 多窗口/多指标并列读数（payload 带标签的
/// 百分比键，如 kimi 5h/周、本机 CPU/内存/磁盘）、"amount" 余额金额（无百分比）、"status" 纯状态
/// （状态灯+摘要，无结构化数值）。持有方是 WidgetTypeDescriptor.DataKinds；词表封闭，渲染/筛选
/// 只认这些键。声明口径=该类型稳定产出的数据形状，与「本次拉没拉到值」无关（CanApply 同口径）。</summary>
public static class DisplayTemplateKinds
{
    public const string Progress = "progress";
    public const string Windows = "windows";
    public const string Amount = "amount";
    public const string Status = "status";

    public static IReadOnlySet<string> None { get; } = new HashSet<string>(StringComparer.Ordinal);

    public static IReadOnlySet<string> ProgressOnly { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Progress,
    };

    /// <summary>多窗口/多指标并列（主值百分比 + 若干带标签的窗口百分比）。</summary>
    public static IReadOnlySet<string> ProgressAndWindows { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Progress,
        Windows,
    };

    /// <summary>只有并列指标、主值百分比未入 state.Progress（copilot/本机：payload 里有带标签百分比，
    /// percent 选择器接通 payload 前不算 progress——不给虚假的确定进度）。</summary>
    public static IReadOnlySet<string> WindowsOnly { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Windows,
    };

    /// <summary>只有余额金额、无任何百分比（deepseek/moonshot 余额）。</summary>
    public static IReadOnlySet<string> AmountOnly { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Amount,
    };

    /// <summary>纯状态型（状态灯+摘要，无结构化数值读数）。</summary>
    public static IReadOnlySet<string> StatusOnly { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Status,
    };

    /// <summary>能力词名（诊断/反馈文案用；经 UiStrings 取词随语言，未认词表回原词——I18N-SETTINGS-1 批 5a）。</summary>
    public static string Describe(string kind) => UiStrings.DisplayKindName(kind);
}

/// <summary>模板可调参数声明（评审 P1 参数表单）：Key 即覆盖到生成树同名 Props 键的参数，
/// Kind 词表沿组件中心表单（text/size/tone/severity/spacing/slider）。LabelKey 指 UiStrings
/// display.param.{labelKey}（同键不同模板标签可异：bar.width 条宽 / pool.width 池宽），
/// Label 按访问取词随语言（I18N-SETTINGS-1 批 5a）；未登记键退键本身。</summary>
public sealed record TemplateParameter(
    string Key,
    string LabelKey,
    string Kind,
    string Default,
    double Min = 0,
    double Max = 1)
{
    public string Label => UiStrings.DisplayParamLabel(LabelKey);
}

/// <summary>兼容性判定结果：Ok + 不可用原因（评审 P1 能力匹配——筛选不只给真假，给理由）。</summary>
public sealed record TemplateCompatibility(bool Ok, string? Reason)
{
    public static TemplateCompatibility Yes { get; } = new(true, null);

    public static TemplateCompatibility No(string reason) => new(false, reason);
}

/// <summary>
/// 展示模板注册表（2026-10-18 外部评审 P1，2026-10-22 评审 P0/P1 能力闭环升级）：
/// 「数据显示成什么样」的成品样式单源。每个模板 = 一份声明式树生成器（纯函数，动态值全部经
/// 绑定注入，状态到了才显值——fail-closed 口径与渲染链一致）+ 能力门槛 Requires（类型级稳定
/// 数据能力，经 WidgetTypeDescriptor.DataKinds 判断，不看当前值——「这次没值」≠「不支持进度」）。
/// 类型词汇只用渲染注册表已知键（ring / pool 与本批 App 侧工厂同落地）；百分比数值取数走
/// percent 选择器（ComponentBindingEngine）。高级组合（手工拼树）不经过本表——树编辑器口径不变。
/// 模板身份可从已落盘树反解（Identify），恢复选择不再默认横条；尺寸下限（MinTileHeightDips）
/// 供 tile 宿主按模板放大行高防裁切（评审 P2）。
/// </summary>
public static class DisplayTemplates
{
    private const string State = ComponentBindingSource.KindState;
    private const string Selector = ComponentBindingSource.KindSelector;
    private const string Const = ComponentBindingSource.KindConst;

    /// <summary>看板状态行紧凑带的行高预算（DIP，2026-11-25 用户令 SET-UX-ROW-2）：模板声明的最小行高
    /// 超出即不适用该面。口径取 40 的依据是 CI 实证（取证场景 AE3/SF3 在 row 面套用圆环并断言落盘
    /// 通过）——单行族（横条 32 / 圆环 34 / 水位 34 / 状态行 32）行内可承载；被挡的是 48/60 的多行
    /// 结构（数字卡/额度多窗/本机多指标），紧凑单行带塞不下。</summary>
    public const double RowSurfaceHeightBudgetDips = 40;

    /// <summary>模板声明：Id 稳定键（Name/Desc 经 UiStrings display.template.{Id}.* 按访问取词随语言，
    /// I18N-SETTINGS-1 批 5a）/ Requires 数据能力门槛 / Parameters 可调参数（生成器的参数覆盖表）/
    /// MinTileHeightDips tile 面最小高 / Builder 生成树根（每次调用新实例，参数覆盖在返回前就地生效）。</summary>
    public sealed record DisplayTemplate(
        string Id,
        IReadOnlySet<string> Requires,
        IReadOnlyDictionary<string, TemplateParameter> Parameters,
        double MinTileHeightDips,
        Func<IReadOnlyDictionary<string, string>?, ComponentDescriptor> Builder)
    {
        /// <summary>模板显示名（未登记 Id 退 Id 本身）。</summary>
        public string Name => UiStrings.DisplayTemplateName(Id);

        /// <summary>模板一句话说明（未登记 Id 退 Id 本身）。</summary>
        public string Desc => UiStrings.DisplayTemplateDesc(Id);

        /// <summary>旧口径兼容位（测试/调用面）：RequiresProgress = 含 progress 能力。</summary>
        public bool RequiresProgress => Requires.Contains(DisplayTemplateKinds.Progress);

        /// <summary>生成树根（无参便捷口；参数覆盖走带覆盖重载）。</summary>
        public ComponentDescriptor Build() => Builder(null);

        /// <summary>带参数覆盖生成：键在模板声明参数内且落树内同名 Props 才生效，slider 越界钳位
        /// （调用面表单已钳，此处兜底防手改 JSON 绕过）。</summary>
        public ComponentDescriptor Build(IReadOnlyDictionary<string, string> overrides)
        {
            var tree = Builder(overrides);
            if (overrides is { Count: > 0 })
            {
                ClampSliders(tree, Parameters);
            }
            return tree;
        }

        private static void ClampSliders(
            ComponentDescriptor node,
            IReadOnlyDictionary<string, TemplateParameter> schema)
        {
            foreach (var (key, value) in node.Props)
            {
                if (schema.TryGetValue(key, out var spec)
                    && string.Equals(spec.Kind, "slider", StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var number))
                {
                    node.Props[key] = Math.Clamp(number, spec.Min, spec.Max)
                        .ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            foreach (var child in node.Children)
            {
                if (child is not null)
                {
                    ClampSliders(child, schema);
                }
            }
        }
    }

    public static IReadOnlyList<DisplayTemplate> All { get; } =
    [
        new("bar",
            DisplayTemplateKinds.ProgressOnly,
            ParamMap(new TemplateParameter("width", "bar.width", "slider", "220", 40, 320)),
            32,
            static overrides => WithParamOverrides(
                Group("column", Props(("gap", "sm")),
                    Leaf("text", null, Bind("text", State, "summary")),
                    Leaf("progress", Props(("width", "220")), Bind("progress", State, "progress"))),
                "width", overrides)),
        new("ring",
            DisplayTemplateKinds.ProgressOnly,
            ParamMap(
                new TemplateParameter("size", "ring.size", "slider", "30", 16, 96),
                new TemplateParameter("thickness", "ring.thickness", "slider", "3", 1, 8)),
            34,
            static overrides => WithParamOverrides(
                Group("row", Props(("gap", "md")),
                    Leaf("ring", Props(("size", "30"), ("thickness", "3")), Bind("progress", State, "progress")),
                    Leaf("text", null, Bind("text", State, "summary"))),
                "size", overrides, "thickness")),
        new("number",
            DisplayTemplateKinds.ProgressOnly,
            ParamMap(new TemplateParameter("fontSize", "number.fontSize", "slider", "22", 12, 40)),
            48,
            static overrides => WithParamOverrides(
                Group("column", Props(("gap", "sm")),
                    Leaf("metric", Props(("fontSize", "22")), Bind("value", Selector, "percent")),
                    Leaf("text", Props(("size", "caption")), Bind("text", State, "summary"))),
                "fontSize", overrides)),
        new("pool",
            DisplayTemplateKinds.ProgressOnly,
            ParamMap(
                new TemplateParameter("width", "pool.width", "slider", "30", 16, 96),
                new TemplateParameter("height", "pool.height", "slider", "30", 16, 96)),
            34,
            static overrides => WithParamOverrides(
                Group("row", Props(("gap", "md")),
                    Leaf("pool", Props(("width", "30"), ("height", "30")), Bind("progress", State, "progress")),
                    Leaf("text", null, Bind("text", State, "summary"))),
                "width", overrides, "height")),
        new("statusline",
            DisplayTemplateKinds.None,
            ParamMap(new TemplateParameter("size", "statusline.size", "slider", "10", 4, 24)),
            32,
            static overrides => WithParamOverrides(
                Group("row", Props(("gap", "sm")),
                    Leaf("statusdot", Props(("size", "10")), Bind("severity", State, "severity")),
                    Leaf("text", null, Bind("text", State, "summary"))),
                "size", overrides)),
        // SET-UX-07 ①「额度主窗口 + 次窗口摘要」：主窗口走 state.Progress 进度条（provider 已按
        // 主窗口径产值），次窗口读数走 quota-windows 选择器（多窗聚合文本，单窗/全缺 = 空行不占位）。
        new("quotaline",
            DisplayTemplateKinds.ProgressAndWindows,
            ParamMap(new TemplateParameter("width", "quotaline.width", "slider", "220", 40, 320)),
            48,
            static overrides => WithParamOverrides(
                Group("column", Props(("gap", "sm")),
                    Leaf("text", null, Bind("text", State, "summary")),
                    Leaf("progress", Props(("width", "220")), Bind("progress", State, "progress")),
                    Leaf("text", Props(("size", "caption")), Bind("text", Selector, "quota-windows"))),
                "width", overrides)),
        // SET-UX-07 ①「资源主值 + 并列状态」：payload 百分比键直读（percent-of 选择器），
        // 每行 when=has:payload.{key}——缺键行整行隐藏（各来源分别处理缺失，不渲染空壳行）。
        new("metricgrid",
            DisplayTemplateKinds.WindowsOnly,
            ParamMap(),
            60,
            static _ => Group("column", Props(("gap", "sm")),
                MetricRow(UiStrings.DisplayMetricCpu, "cpu_percent"),
                MetricRow(UiStrings.DisplayMetricMemory, "mem_percent"),
                MetricRow(UiStrings.DisplayMetricDisk, "disk_percent"))),
    ];

    /// <summary>按当前值筛选（旧口径回退面）：无状态或无百分比 → 只给不要求进度的模板。
    /// 请优先用带 dataKinds 的重载（能力级判断，空状态也可按类型能力列全）。</summary>
    public static IReadOnlyList<DisplayTemplate> Compatible(WidgetState? state)
        => Compatible(null, state);

    /// <summary>能力级筛选（评审 P1）：类型声明能力为准（dataKinds 缺位才回退当前值推断）；
    /// 空状态/离线只要类型产百分比，横条/圆环/数字卡/水位照列——不把「这次没值」等同「不支持」。</summary>
    public static IReadOnlyList<DisplayTemplate> Compatible(IReadOnlySet<string>? dataKinds, WidgetState? state)
        => All.Where(template => CanApply(template, dataKinds, "tile", state).Ok).ToArray();

    /// <summary>兼容性判定（评审 P1 能力匹配）：面词汇封闭校验 + 能力门槛 + 缺能力给人话原因（经 UiStrings 随语言）。</summary>
    public static TemplateCompatibility CanApply(
        DisplayTemplate template,
        IReadOnlySet<string>? dataKinds,
        string surface,
        WidgetState? state)
    {
        if (surface is not ("tile" or "row" or "detail"))
        {
            return TemplateCompatibility.No(UiStrings.DisplayCompatSurface(surface));
        }
        if (surface == "row" && template.MinTileHeightDips > RowSurfaceHeightBudgetDips)
        {
            // SET-UX-ROW-2：面维度适用性——高度超预算的模板对紧凑行不适用，置灰带原因（不再静默剔除）。
            return TemplateCompatibility.No(UiStrings.DisplayCompatRowBudget(
                template.MinTileHeightDips.ToString(System.Globalization.CultureInfo.InvariantCulture),
                RowSurfaceHeightBudgetDips.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        var missing = template.Requires
            .Where(required => dataKinds is null
                ? !(state is { Progress: { } }) // 能力未声明：回退当前值推断（旧口径）
                : !dataKinds.Contains(required))
            .Select(DisplayTemplateKinds.Describe)
            .ToArray();
        return missing.Length == 0
            ? TemplateCompatibility.Yes
            : TemplateCompatibility.No(UiStrings.DisplayCompatMissingKind(missing[0]));
    }

    /// <summary>模板身份反解（评审 P0 样式恢复）：已落盘树结构（含绑定/子件）与某模板默认产物
    /// 全等即该模板 Id（比对跳过参数键——参数已改仍是该模板）；自定义树/无树回 null。</summary>
    public static string? Identify(ComponentDescriptor? root)
    {
        if (root is null)
        {
            return null;
        }
        foreach (var template in All)
        {
            if (StructureEquals(template.Build(), root,
                new HashSet<string>(template.Parameters.Keys, StringComparer.OrdinalIgnoreCase)))
            {
                return template.Id;
            }
        }
        return null;
    }

    /// <summary>该模板在 tile 面所需最小高（无匹配模板按常规档下限 0，不放大行高）。</summary>
    public static double MinTileHeightDipsOf(ComponentDescriptor? root)
    {
        var id = Identify(root);
        if (id is null)
        {
            return 0;
        }
        return All.First(template => template.Id == id).MinTileHeightDips;
    }

    /// <summary>取模板定义（未知 Id 返回空列表，调用方按空处理）。</summary>
    public static IReadOnlyList<DisplayTemplate> Match(string id)
        => All.Where(template => template.Id == id).ToArray();

    // —— 生成与比对（内部纯函数）——

    private static Dictionary<string, TemplateParameter> ParamMap(params TemplateParameter[] items)
    {
        var map = new Dictionary<string, TemplateParameter>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            map[item.Key] = item;
        }
        return map;
    }

    /// <summary>参数覆盖：树内同名 Props 键就地覆盖（slider 词钳到声明区间，非法值回默认——
    /// 调用面表单已钳，此处兜底防手改 JSON 绕过）。覆盖键不在任何节点上 = 无效果（不猜）。</summary>
    private static ComponentDescriptor WithParamOverrides(
        ComponentDescriptor root,
        string firstKey,
        IReadOnlyDictionary<string, string>? overrides,
        params string[] otherKeys)
    {
        if (overrides is not { Count: > 0 })
        {
            return root;
        }
        var keys = new List<string> { firstKey };
        keys.AddRange(otherKeys);
        WalkProps(root, keys, overrides);
        return root;
    }

    private static void WalkProps(
        ComponentDescriptor node,
        IReadOnlyList<string> keys,
        IReadOnlyDictionary<string, string> overrides)
    {
        foreach (var key in keys)
        {
            if (overrides.TryGetValue(key, out var value) && node.Props.ContainsKey(key))
            {
                node.Props[key] = value;
            }
        }
        foreach (var child in node.Children)
        {
            if (child is not null)
            {
                WalkProps(child, keys, overrides);
            }
        }
    }

    /// <summary>结构全等（Identify 用）：Type/子件数/绑定序与值/Props（跳过 skipKeys 参数键）逐项比。</summary>
    private static bool StructureEquals(
        ComponentDescriptor left,
        ComponentDescriptor right,
        IReadOnlySet<string> skipKeys)
    {
        if (!string.Equals(left.Type, right.Type, StringComparison.Ordinal))
        {
            return false;
        }
        if (!string.Equals(left.Id, right.Id, StringComparison.Ordinal))
        {
            return false;
        }
        if (!PropsEqual(left.Props, right.Props, skipKeys))
        {
            return false;
        }
        if (left.Bindings.Count != right.Bindings.Count
            || !left.Bindings.Zip(right.Bindings).All(pair => BindingEquals(pair.First, pair.Second)))
        {
            return false;
        }
        return left.Children.Count == right.Children.Count
            && left.Children.Zip(right.Children).All(pair => StructureEquals(pair.First, pair.Second, skipKeys));
    }

    private static bool BindingEquals(ComponentBinding? left, ComponentBinding? right)
        => left is not null && right is not null
            && string.Equals(left.Field, right.Field, StringComparison.Ordinal)
            && left.Source is not null && right.Source is not null
            && string.Equals(left.Source.Kind, right.Source.Kind, StringComparison.Ordinal)
            && string.Equals(left.Source.Ref, right.Source.Ref, StringComparison.Ordinal)
            && ArgsEqual(left.Source.Args, right.Source.Args);

    private static bool ArgsEqual(
        IReadOnlyDictionary<string, string>? left,
        IReadOnlyDictionary<string, string>? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }
        return left.Count == right.Count
            && left.All(pair => right.TryGetValue(pair.Key, out var value)
                && string.Equals(value, pair.Value, StringComparison.Ordinal));
    }

    private static bool PropsEqual(
        Dictionary<string, string> left,
        Dictionary<string, string> right,
        IReadOnlySet<string> skipKeys)
    {
        var leftKept = left.Keys.Where(key => !skipKeys.Contains(key)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rightKept = right.Keys.Where(key => !skipKeys.Contains(key)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!leftKept.SetEquals(rightKept))
        {
            return false;
        }
        return leftKept.All(key =>
            right.TryGetValue(key, out var value)
            && string.Equals(value, left[key], StringComparison.Ordinal));
    }

    private static ComponentDescriptor Leaf(string type, Dictionary<string, string>? props = null, params ComponentBinding[] bindings)
        => new()
        {
            Type = type,
            Props = props ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            Bindings = [.. bindings],
        };

    private static ComponentDescriptor Group(string type, Dictionary<string, string>? props, params ComponentDescriptor[] children)
        => new()
        {
            Type = type,
            Props = props ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            Children = [.. children],
        };

    private static Dictionary<string, string> Props(params (string Key, string Value)[] items)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in items)
        {
            map[key] = value;
        }
        return map;
    }

    private static ComponentBinding Bind(string field, string kind, string reference)
        => new()
        {
            Field = field,
            Source = new ComponentBindingSource { Kind = kind, Ref = reference },
        };

    /// <summary>带 Args 的绑定（SET-UX-07 percent-of 的 key 参数、const 字面量 value）。</summary>
    private static ComponentBinding BindWith(string field, string kind, string reference, params (string Key, string Value)[] args)
        => new()
        {
            Field = field,
            Source = new ComponentBindingSource { Kind = kind, Ref = reference, Args = Props(args) },
        };

    /// <summary>单行指标（metricgrid 行工厂）：标签（const 字面量）+ 数值（percent-of 指定键），
    /// 行级 when=has:payload.{key} 缺键整行隐藏（ComponentVisibility 同词汇）。</summary>
    private static ComponentDescriptor MetricRow(string label, string key)
        => Group("row", Props(("gap", "sm"), ("when", $"has:payload.{key}")),
            Leaf("text", Props(("size", "caption")), BindWith("text", Const, "value", ("value", label))),
            Leaf("metric", null, BindWith("value", Selector, "percent-of", ("key", key))));
}
