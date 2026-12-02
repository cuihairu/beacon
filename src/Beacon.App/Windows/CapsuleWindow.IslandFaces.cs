using System.Runtime.InteropServices;
using Beacon.App.Components;
using Beacon.App.Infrastructure;
using Beacon.App.Services;
using Beacon.Core.Events;
using Beacon.Core.Models;
using Beacon.Core.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Graphics;

namespace Beacon.App.Windows;


public sealed partial class CapsuleWindow
{
    /// <summary>岛收起态展示计划推送（ISLAND-D1..D3，2026-11-09 用户令）：App 按
    /// IslandDisplayPlan.Compute 产出（展示方式/上岛白名单/真实状态全部 Core 决策），本窗只做渲染。
    /// 同一 UI 线程派发口径（App 侧 Dispatcher.EnqueueGuarded），存值即按最新计划重画。</summary>
    public void UpdateIslandPlan(IslandPlan plan)
    {
        _islandPlan = plan;
        if (_island)
        {
            RefreshBadge();
        }
    }

    /// <summary>岛收起态内容重建（ISLAND-D1..D3）：计划驱动（App 推送后唯一渲染路径）——
    /// 面上顺序=计划面序（虚拟环/条在前、上岛白名单续后），宽度自适应仍由 ApplySize 实测收口；
    /// 轮播徽标（未读/异常计数）前置；空计划=岛只剩品牌标。计划未喂数时回退既有环/条双面逻辑。</summary>
    private FrameworkElement? BuildIslandContent()
    {
        if (_islandPlan is not { } plan)
        {
            return null; // RefreshBadge 回退旧逻辑（启动段首帧兜底，App 首推即覆盖）
        }
        if (plan.Faces.Count == 0 && !plan.BadgeVisible)
        {
            return null; // 空计划：组件中心说了算，无兜底无默认（ISLAND-RING-1 口径）
        }

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (plan.BadgeVisible && !BadgeDuplicated(plan))
        {
            // 轮播徽标：未读优先、异常次之（计划已裁决），计数文本与现环心数字同口径
            row.Children.Add(new TextBlock
            {
                Text = plan.BadgeCount.ToString(),
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ThemeColors.IslandText()),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        foreach (var face in plan.Faces)
        {
            row.Children.Add(FaceHost(face, IslandFaceView(face)));
        }
        return row;
    }

    /// <summary>徽章去重（BEACON-PROTO-001 交付3，2026-11-28 用户令「徽章只在数值≠主文本时出现」）：
    /// 徽章数值与行内任一主文本（面标签/主读数）同值时不再渲染徽标——同一数据两处显示
    /// （用户旧装机「文本 78 + 红徽章 78」实害）不允许复发。AA-1 B1 的「徽标可见即清虚拟面读数」
    /// 是位置法（虚拟环/条让位），这里是数值法兜底：真实组件面的标签/读数撞上徽章计数也拦。</summary>
    private static bool BadgeDuplicated(IslandPlan plan)
    {
        var badgeText = plan.BadgeCount.ToString();
        return plan.Faces.Any(face => face.Text == badgeText || face.Metric == badgeText);
    }

    /// <summary>单面视图：环/条/灯点chip 三形（计划裁决，本方法只按形画）。环/条尺寸沿用
    /// ISLAND-RING-1 口径（环 Ø22/弦2.5、条 56×5），chip=级别灯点+组件标签（摘要走 hover 预览）。
    /// SET-UX-07 ②：条面带 Metric（周期+主值成对，如「5h 65%」）时补标签+读数——收起行保留
    /// 来源短名/周期/主值；Metric 空（虚拟条/无结构化值）保持裸条原几何（既有像素取证不漂）。</summary>
    private FrameworkElement IslandFaceView(IslandFace face)
    {
        var color = _palette.SeverityColor(face.Severity);
        var track = ThemeColors.Halo(color, 80);
        // V2-STYLE-3：岛位置样式档改变进度几何——pool=环、bar/aquarium=条（岛空间紧，
        // aquarium 以整条满宽呈现，波纹由条填充表达，不放整行水族箱）。无进度/chip 面不受影响。
        if (face.Kind == "bar" && string.Equals(face.Style, ProgressStyles.Pool, StringComparison.Ordinal))
        {
            return Components.RingProgressBadge.Build(IslandRingSize, IslandRingThickness,
                face.Progress ?? 0, color, track, face.Metric.Length > 0 ? face.Metric : face.Text, ThemeColors.IslandText());
        }
        if (face.Kind == "bar" && string.Equals(face.Style, ProgressStyles.Aquarium, StringComparison.Ordinal))
        {
            var aqua = Components.BarProgressBadge.Build(IslandBarWidth + 18, IslandBarThickness + 2,
                face.Progress ?? 0, color, track);
            if (face.Metric.Length == 0)
            {
                return aqua;
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock { Text = face.Metric, FontSize = 11, Foreground = new SolidColorBrush(ThemeColors.IslandText()) });
            row.Children.Add(aqua);
            return row;
        }
        return face.Kind switch
        {
            "ring" => Components.RingProgressBadge.Build(IslandRingSize, IslandRingThickness,
                face.Progress ?? 0, color, track, face.Text, ThemeColors.IslandText()),
            "bar" when face.Metric.Length > 0 => BarFace(face, color, track),
            "bar" => Components.BarProgressBadge.Build(IslandBarWidth, IslandBarThickness,
                face.Progress ?? 0, color, track),
            _ => ChipFace(face, color),
        };
    }

    /// <summary>数据条面（SET-UX-07 ②）：标签（来源短名）+ 主读数（如「5h 65%」）+ 进度条。</summary>
    private FrameworkElement BarFace(IslandFace face, global::Windows.UI.Color color, global::Windows.UI.Color track)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(new TextBlock
        {
            Text = face.Text,
            FontSize = 11,
            Foreground = new SolidColorBrush(ThemeColors.IslandText()),
            MaxWidth = 72, // 标签截断不撑宽岛（读数优先可见）
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock
        {
            Text = face.Metric,
            FontSize = 11,
            Foreground = new SolidColorBrush(ThemeColors.IslandText()),
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(Components.BarProgressBadge.Build(IslandBarWidth, IslandBarThickness,
            face.Progress ?? 0, color, track));
        return row;
    }

    /// <summary>灯点 chip 面：级别灯点（占位=空心描边+文字降透明度，不渲染真实数值）+ 组件标签。
    /// 摘要进 tooltip（真实数据可见，占位面不造摘要）。</summary>
    private FrameworkElement ChipFace(IslandFace face, global::Windows.UI.Color color)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(face.Placeholder
            ? new Ellipse { Width = 8, Height = 8, Stroke = new SolidColorBrush(color), StrokeThickness = 1.5 }
            : new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(color) });
        row.Children.Add(new TextBlock
        {
            Text = face.Text,
            FontSize = 11,
            Foreground = face.Placeholder
                ? new SolidColorBrush(ThemeColors.IslandText()) { Opacity = 0.55 }
                : new SolidColorBrush(ThemeColors.IslandText()),
            MaxWidth = 96, // 收起行上限内的标签截断（超长省略，不撑宽岛）
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (face.Metric.Length > 0)
        {
            // SET-UX-07 ②：无进度组件（本机）收起面也带主读数（「CPU 12%」），标签不因读数挤没
            row.Children.Add(new TextBlock
            {
                Text = face.Metric,
                FontSize = 11,
                Foreground = new SolidColorBrush(ThemeColors.IslandText()) { Opacity = 0.8 },
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        if (!string.IsNullOrEmpty(face.Summary))
        {
            ToolTipService.SetToolTip(row, face.Summary);
        }
        return row;
    }

    /// <summary>面宿主（点击路由锚）：Tag 挂 WidgetId（虚拟环/条 id 或真实 id），释放时命中测试
    /// 按 Tag 路由——整岛单击开板口径不变，真实组件面单击走 IslandWidgetActivated（ISLAND-D4）。
    /// UIA：AutomationId 只挂在 Grid 上不进 UIA 树（记忆坑），补 SetName 造 peer 供取证锚定；
    /// 容器换 FaceHostGrid（Grid 默认 peer 无 InvokePattern，读屏/取证无法直达组件下钻）。</summary>
    private FrameworkElement FaceHost(IslandFace face, FrameworkElement view)
    {
        var host = new FaceHostGrid
        {
            Tag = face.WidgetId,
            VerticalAlignment = VerticalAlignment.Center,
        };
        host.FaceClicked += RouteFaceClick;
        host.Children.Add(view);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(host, $"island-face-{face.WidgetId}");
        // SET-UX-07 ②：可读名带主读数（「id 标签 5h 38%」）——读屏与取证同名直达周期+主值
        var faceName = string.Join(" ", new[] { face.WidgetId, face.Text, face.Metric }.Where(part => part.Length > 0));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(host, faceName.Length > 0 ? faceName : face.WidgetId);
        return host;
    }

    /// <summary>Invoke 语义的 released 单击同款路由：命中真实组件面 → IslandWidgetActivated
    /// （App 做看板定位/处置直达），虚拟环/条面 → 整岛开板。坐标版 RouteIslandClick 走
    /// FaceIdAt 命中同批 Tag 锚，两条入口路由语义恒一致。</summary>
    private void RouteFaceClick(FrameworkElement host)
    {
        if (host.Tag is string faceId
            && faceId != Beacon.Core.Services.ComponentCenterCatalog.IslandRingId
            && faceId != Beacon.Core.Services.ComponentCenterCatalog.IslandBarId)
        {
            IslandWidgetActivated?.Invoke(faceId);
            return;
        }
        OpenPanelRequested?.Invoke();
    }

    /// <summary>面宿主容器：OnCreateAutomationPeer 换可 Invoke peer（Grid 默认 peer 无
    /// InvokePattern）。Invoke 语义=released 单击同款路由（FaceClicked → RouteFaceClick）——
    /// 读屏用户与取证脚本直达组件下钻，真实指针路径不动。</summary>
    private sealed class FaceHostGrid : Grid
    {
        public event Action<FrameworkElement>? FaceClicked;

        protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer()
        {
            return new FaceInvokePeer(this);
        }

        private sealed class FaceInvokePeer : Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer,
            global::Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider
        {
            public FaceInvokePeer(FrameworkElement owner) : base(owner)
            {
            }

            protected override object GetPatternCore(Microsoft.UI.Xaml.Automation.Peers.PatternInterface patternInterface)
            {
                return patternInterface == Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke
                    ? this
                    : base.GetPatternCore(patternInterface);
            }

            public void Invoke()
            {
                if (Owner is FaceHostGrid host)
                {
                    host.FaceClicked?.Invoke(host);
                }
            }
        }
    }

    /// <summary>释放点命中的岛面 WidgetId（Drag.OnPointerReleased 单击分支调用）：命中面宿主
    /// （Tag 为字符串）返回其 id，未命中/未就绪返回 null。虚拟环/条 id 由调用方归口开板。</summary>
    private string? FaceIdAt(PointerRoutedEventArgs e)
    {
        if (!_island || IslandProgress.Visibility != Visibility.Visible || IslandProgress.Content is null)
        {
            return null;
        }
        var point = e.GetCurrentPoint(Root).Position;
        foreach (var element in VisualTreeHelper.FindElementsInHostCoordinates(point, Root))
        {
            if (element is FrameworkElement { Tag: string id } && id.Length > 0)
            {
                return id;
            }
        }
        return null;
    }

    /// <summary>释放单击路由（ISLAND-D4）：命中真实组件面 → IslandWidgetActivated（App 做看板定位/
    /// 处置直达）；命中虚拟环/条面或未命中 → 整岛开板（OpenPanelRequested 口径不变）。</summary>
    private void RouteIslandClick(PointerRoutedEventArgs e)
    {
        var faceId = FaceIdAt(e);
        if (faceId is not null
            && faceId != Beacon.Core.Services.ComponentCenterCatalog.IslandRingId
            && faceId != Beacon.Core.Services.ComponentCenterCatalog.IslandBarId)
        {
            IslandWidgetActivated?.Invoke(faceId);
            return;
        }
        OpenPanelRequested?.Invoke();
    }
}
