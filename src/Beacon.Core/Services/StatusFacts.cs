namespace Beacon.Core.Services;

using Beacon.Core.Models;

/// <summary>
/// 聚合状态语义口径（全产品唯一来源）：把「一组 Severity」压缩成整体消费面共用的
/// 语义等级（Ok / Warn / Error）与分级计数，消除各宿主各自判定「是否正常」造成的漂移。
///
/// 背景：岛/托盘用 Success+Info=ok、看板用 Max(Severity)，纯 Info 时看板曾上蓝灯
/// （AccentFill）而文案说「正常」。本类把所有「整体状态灯 / 状态 chip / 托盘灯 / 岛灯」
/// 的判定收在一处；单条事件的原始 Severity 着色（Info=蓝，如 PR 打开）不属于本类职责。
/// </summary>
public static class StatusFacts
{
    /// <summary>整体消费面语义等级：Ok 含 Success 与 Info（Info 是信息态，不是异常）。</summary>
    public enum Tier
    {
        Ok = 0,
        Warn = 1,
        Error = 2,
    }

    /// <summary>
    /// 归一化整体 Severity 到三态：Info 视作 Success（正常基线），Critical 折叠为 Error。
    /// 用于需要以 Severity 形式喂给 SeverityColor 的调用点：纯 Info 上绿灯而非蓝色强调，
    /// Critical 与 Error 同色（v2 语义色表与文案表只有 success/warning/error 三档，无 critical 键）。
    /// 必须让此处与 Counts→Classify→ToSeverity 同口径——否则同一 Critical 事件在
    /// 走 Normalize 的托盘/岛灯与走三态的胶囊/看板 chip 上会分裂成两种颜色。
    /// </summary>
    public static Severity Normalize(Severity overall)
        => overall switch
        {
            Severity.Info => Severity.Success,
            Severity.Critical => Severity.Error,
            _ => overall,
        };

    /// <summary>从所有组件 Severity 求归一化后的整体等级（空集=Success；与 Classify(Counts) 同口径）。</summary>
    public static Severity OverallOf(IEnumerable<Severity> severities)
    {
        var overall = Severity.Success;
        foreach (var severity in severities)
        {
            overall = overall.Max(Normalize(severity));
        }
        return overall;
    }

    /// <summary>分级计数：ok=Success+Info、warn=Warning、error=Error+Critical。供计数文案与份额计算共用。</summary>
    public static (int Ok, int Warn, int Error) Counts(IEnumerable<Severity> severities)
    {
        var ok = 0;
        var warn = 0;
        var error = 0;
        foreach (var severity in severities)
        {
            switch (severity)
            {
                case Severity.Success:
                case Severity.Info:
                    ok++;
                    break;
                case Severity.Warning:
                    warn++;
                    break;
                case Severity.Error:
                case Severity.Critical:
                    error++;
                    break;
            }
        }
        return (ok, warn, error);
    }

    /// <summary>三态判定：有 Error/Critical 为 Error，否则有 Warning 为 Warn，否则 Ok。</summary>
    public static Tier Classify(int warn, int error)
        => error > 0 ? Tier.Error : warn > 0 ? Tier.Warn : Tier.Ok;

    /// <summary>由分级计数推归一化 Severity，便于直接喂 SeverityColor（Error 档取 Error 即可）。</summary>
    public static Severity ToSeverity(Tier tier)
        => tier switch
        {
            Tier.Warn => Severity.Warning,
            Tier.Error => Severity.Error,
            _ => Severity.Success,
        };

    /// <summary>三态文案键（UiStrings 稳定键，随语言取词；与可见文案解耦，供 CI 语义锚复用）。</summary>
    public const string TextKeyOk = "board.statusNormal";
    public const string TextKeyWarn = "board.statusWarn";
    public const string TextKeyError = "board.statusError";

    /// <summary>三态对应的 UiStrings 稳定文案键。</summary>
    public static string TextKey(Tier tier)
        => tier switch
        {
            Tier.Warn => TextKeyWarn,
            Tier.Error => TextKeyError,
            _ => TextKeyOk,
        };

    /// <summary>三态文案（按当前语言取词）。所有整体状态 chip / 分区文案共用，判定逻辑单点化。</summary>
    public static string Text(Tier tier) => UiStrings.Get(TextKey(tier));

    /// <summary>三态语义颜色键（与 PaletteResolver.KeyOf 同词表），供需直接按语义键着色的调用点。</summary>
    public static string ColorKey(Tier tier) => PaletteResolver.KeyOf(ToSeverity(tier));
}
