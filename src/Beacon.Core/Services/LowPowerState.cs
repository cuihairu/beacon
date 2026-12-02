namespace Beacon.Core.Services;

/// <summary>省电档运行时钩子（V2-GENERAL-1）：Core 平台无关，电池状态由宿主（App 侧 Windows.System.Power）
/// 注入。未注入时默认 false（桌面/无电池机按原间隔走，零行为变更）。WidgetHost.RegisterWidgets 在
/// AppConfig.LowPowerReducePolling + 本钩子为 true 时把生效间隔拉长（电池供电不频繁唤醒）。</summary>
public static class LowPowerState
{
    /// <summary>默认 disconnected/无电池 → false；宿主启动时赋实际检测委托。</summary>
    public static Func<bool> IsBatteryPowered { get; set; } = static () => false;

    /// <summary>省电拉长系数（×2）：电池供电且用户开启省电档时应用到全局/档位覆盖间隔；
    /// 组件级显式覆盖也一并拉长（用户明确开了省电，所有自动刷新都该变稀）。</summary>
    public const int IntervalFactor = 2;
}
