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
    /// <summary>悬浮岛形态开关（display-modes-analysis §7 Phase 2，config.capsuleIsland 默认关=现状）：
    /// 开=顶部居中锚定，收起态计数文本让位给「品牌标 + 未读/异常徽标」；关=经典胶囊逐字节不动。
    /// §1 只读契约不变：点击仍走 OpenPanelRequested（App.xaml.cs 接 quickPanel.Toggle，不新增岛内操作）。
    /// Activate 前调用时 _appWindow 未就绪——只翻标志与元素可见性，位置由 OnLoaded 的 RestorePosition
    /// 按 _island 分支落；运行中切换则即时重排。</summary>
    public void SetIslandMode(bool island)
    {
        if (_island == island)
        {
            return;
        }
        _island = island;
        if (!island && _ruleHidden)
        {
            _ruleHidden = false; // 避让只对岛形态生效：切回经典胶囊立即回场
            if (_showAllowed && _appWindow is not null)
            {
                _appWindow.Show();
            }
        }

        ApplyIslandChrome();
        CountText.Visibility = island ? Visibility.Collapsed : Visibility.Visible;
        BrandMark.Visibility = island ? Visibility.Visible : Visibility.Collapsed;
        RefreshBadge();
        if (_appWindow is not null)
        {
            ApplySize(); // 收起态内容宽变了（计数文本 ↔ 徽标+品牌标），重排后按锚点重贴
            RestorePosition();
        }
    }

    /// <summary>岛形态视觉重做（Dynamic Island 口径，2026-11-06 实机截图诊断驱动）：近实色黑药丸
    /// （DesktopAcrylic 在亮壁纸上把灰底稀释成「看不清」，恒黑底对比恒定）、发丝白描边只做形态分层、
    /// 健康环退场（整环读作 spinner 且与灯点双绿冗余——单灯点+晕扛状态）、字恒近白、间距放宽。
    /// 经典胶囊逐字节不动：首切岛前快照 XAML 原值，切回即还原。</summary>
    private void ApplyIslandChrome()
    {
        if (!_chromeCaptured)
        {
            _classicPillBackground = RootBorder.Background;
            _classicPillBorder = RootBorder.BorderBrush;
            _classicPadding = RootBorder.Padding;
            _classicRowSpacing = PillRow.Spacing;
            _classicBrandForeground = BrandMark.Foreground;
            _classicPreviewBackground = SourcePreview.Background;
            _classicPreviewBorder = SourcePreview.BorderBrush;
            _classicBorderThickness = RootBorder.BorderThickness;
            _classicCornerRadius = RootBorder.CornerRadius;
            _classicPreviewThickness = SourcePreview.BorderThickness;
            _classicStackMargin = SurfaceStack.Margin;      // 经典无内缩（岛 NotchInset 30 才有）
            _classicPillAlign = PillRow.HorizontalAlignment; // 经典 Stretch（岛才居中）——default() 会落 Left，必须快照
            _classicStackAlign = SurfaceStack.VerticalAlignment;
            _chromeCaptured = true;
        }
        if (_island)
        {
            // 底色交给曲面 Path（否则 Border 的矩形底会把肩部/底角的轮廓填平，岛退化成方块——
            // 真机实测：矩形底 + 同色曲面叠加后四边全直，肩部完全看不见）
            RootBorder.Background = null; // 无底色：曲面填充只由 IslandSurface 画（Background 可空，切回经典由快照还原）
            // 窗口级亚克力摘除（岛灰板根因修复，2026-11-16 用户拍板方案 A）：DesktopAcrylic 是窗矩形
            // 全幅材质、不随内容镂空，黑曲面外那圈窗内区域露出灰蒙底=「岛周围一层灰色底板」。岛态
            // 收起/展开同窗恒摘；切回经典由 else 分支重挂 _classicBackdrop 单例。
            SystemBackdrop = null;
            RootBorder.BorderBrush = new SolidColorBrush(ThemeColors.IslandHairline());
            // 药丸画法退场：曲面由 IslandSurface 单路径自绘（顶缘贴屏满宽 + 肩部 + 底角12），
            // 描边/圆角/内边距全从 Border 移走——Path 是 Border 的子元素，Border 若留圆角会把贴顶两角裁掉，
            // 若留内边距 Path 就铺不满曲面（肩部必须伸到窗口两角才读得出「刘海」）。
            RootBorder.BorderThickness = new Thickness(0);
            RootBorder.CornerRadius = new CornerRadius(0);
            RootBorder.Padding = new Thickness(0);
            SurfaceStack.Margin = new Thickness(CapsuleIslandMath.InsetDips, 0, CapsuleIslandMath.InsetDips, 0); // NotchInset 30
            PillArea.MinHeight = CapsuleIslandMath.HeightDips; // 收起行=曲面高 32，行内容垂直居中（BrimDeck 收起态行高口径）
            SurfaceStack.VerticalAlignment = VerticalAlignment.Top; // 窗口含底部 8 DIP 阴影带：内容行钉顶，与 y=0 起的曲面对齐
            PillRow.HorizontalAlignment = HorizontalAlignment.Center; // 刘海默认宽 238：内容居中才左右留白对称
            PillRow.Spacing = 8;
            HealthRing.Visibility = Visibility.Collapsed;
            OverallLightHost.Visibility = Visibility.Collapsed; // 岛收起态：环/条组件扛级别色，灯点双显冗余（ISLAND-RING-1）
            // BEACON-PROTO-001：离线标注已收敛为主卡行单一内联元素（OfflineSuffix），切形态
            // 无横幅/第二行互换——旧 AA-1 B3 的双面二选一随两块副卡退役。
            BrandMark.Foreground = new SolidColorBrush(ThemeColors.IslandText());
            IslandSurface.Visibility = Visibility.Visible;
            IslandSurface.Fill = new SolidColorBrush(ThemeColors.IslandPill());
            // 发丝内缘（BrimDeck 技法）：2px 描边 + UpdateSurfaceOutlineCore 里按曲面矩形裁掉外侧一半
            IslandSurface.Stroke = new SolidColorBrush(ThemeColors.IslandHairline());
            IslandSurface.StrokeThickness = 2;
            // 软阴影层退场（2026-11-08 实机诊断）：刘海=贴顶平齐（Dynamic Island 口径），窗高恒曲面高，
            // 无底部阴影带——旧的两层不透明剪影（Fill=IslandPill + 粗描边 6/14 + 下沉 2/3）在面下叠出
            // 全宽暗带，把岛读成矩形板（真机截图 slab + 桌面剪影随高度变宽实证）。剪影层随窗口一并裁掉，
            // 保留 XAML 节点与 ApplyShadowGeometry 骨架（经典形态切回仍走既有 Collapsed 早退口径）。
            SourcePreview.Background = null; // 预览在曲面内无缝长出（同底色/同描边都多余——展开读作岛变高）
            SourcePreview.BorderThickness = new Thickness(0);
            UpdateSurfaceOutline();
        }
        else
        {
            // 经典亚克力还原（重挂构造期单例，观感与修复前一致——经典形态逐字节不动红线）
            SystemBackdrop = _classicBackdrop;
            RestoreWindowRegion(); // 经典=矩形窗：摘岛曲面裁剪 region（方案 B 配对操作）
            RootBorder.Background = _classicPillBackground;
            RootBorder.BorderBrush = _classicPillBorder;
            RootBorder.Padding = _classicPadding;
            RootBorder.BorderThickness = _classicBorderThickness;
            RootBorder.CornerRadius = _classicCornerRadius;
            SurfaceStack.Margin = _classicStackMargin;
            PillArea.MinHeight = 0;
            PillRow.HorizontalAlignment = _classicPillAlign;
            SurfaceStack.VerticalAlignment = _classicStackAlign;
            PillRow.Spacing = _classicRowSpacing;
            HealthRing.Visibility = Visibility.Visible;
            OverallLightHost.Visibility = Visibility.Visible; // 经典胶囊灯点照旧（G4/G5 像素锚不动）
            HealthRing.Content = StatusRing.Build(16, 2.5, _ringRatio, _ringColor); // 岛期间环停画，切回补最近份额
            RefreshBadge(); // 岛进度面随形态退场（经典无环/条徽标，Content 清空）
            BrandMark.Foreground = _classicBrandForeground;
            IslandSurface.Visibility = Visibility.Collapsed;
            IslandSurface.Data = null;
            IslandShadowStack.Visibility = Visibility.Collapsed; // 经典无阴影带，剪影层一并退场
            IslandShadowNear.Data = IslandShadowFar.Data = null;
            SourcePreview.Background = _classicPreviewBackground;
            SourcePreview.BorderBrush = _classicPreviewBorder;
            SourcePreview.BorderThickness = _classicPreviewThickness;
        }
    }

    /// <summary>按曲面实际尺寸重建岛轮廓（IslandSurfaceOutline → PathGeometry，BrimDeck BuildOutline 同式控制点）。
    /// RootBorder.SizeChanged 每次触发（展开/切形态/换 DPI），经典形态与未就绪早退。</summary>
    private void UpdateSurfaceOutline()
    {
        try
        {
            UpdateSurfaceOutlineCore();
        }
        catch (Exception ex)
        {
            IslandTrace($"UpdateSurfaceOutline FAILED\n{ex}");
            throw;
        }
    }

    private void UpdateSurfaceOutlineCore()
    {
        if (!_island || IslandSurface.Visibility != Visibility.Visible)
        {
            return;
        }

        // 曲面尺寸量窗口客户区真相（物理像素→DIP，与 ApplyIslandRegion 同一真相源），不取布局回调
        // 时的 RootBorder.Actual*——展开迁移期布局拍可先于窗口 Resize 到位（imac 真机 trace：
        // outline 238x64 / root=238x93 的过期拍），region 已按窗真相裁满而曲面按旧尺寸画，region 内
        // 曲面没盖到的部分露出 WinUI3 窗背板（浅色主题=白板，2026-11-25 用户真机「展开态露白板」
        // 病灶之二）。收起态窗高恒 = 曲面高 32（Positioning 无阴影带口径），窗真相与旧特判同值。
        double width;
        double height;
        if (_hwnd != IntPtr.Zero && _appWindow is not null)
        {
            var dpi = NativeMethods.GetDpiForWindow(_hwnd);
            if (dpi <= 0)
            {
                dpi = 96;
            }
            var scale = dpi / 96.0;
            var (chromeWidth, chromeHeight) = NativeMethods.ChromeSizePx(_hwnd);
            var windowSize = _appWindow.Size;
            width = (windowSize.Width - chromeWidth) / scale;
            height = (windowSize.Height - chromeHeight) / scale;
        }
        else
        {
            // 句柄未就绪的启动早期回退布局实测（旧口径）；收起态窗高未定时恒 32
            width = RootBorder.ActualWidth;
            height = SourcePreview.Visibility == Visibility.Visible
                ? RootBorder.ActualHeight
                : CapsuleIslandMath.HeightDips;
        }

        if (!(width > 0) || !(height > 0))
        {
            return;
        }

        PathGeometry BuildOutlineGeometry()
        {
            // WinUI 3 的同一 Geometry 实例不能挂多个 Path.Data（抛「值不在预期范围」）——
            // 曲面与两层阴影剪影各自新建一份（控制点序列相同、实例独立）
            var segs = IslandSurfaceOutline.Build(width, height, CapsuleIslandMath.ShoulderDips, CapsuleIslandMath.BottomRadiusDips, CapsuleIslandMath.TopRadiusDips);
            var move = (IslandSurfaceOutline.Move)segs[0]; // Build 契约：首段恒 Move（上方 w/h>0 守卫已保证非空）
            var figure = new PathFigure
            {
                StartPoint = ToPoint(move.To), // 无肩分支 Move=(tr,0)：顶角弧起点，不再是恒 (0,0)
                IsClosed = true,
                IsFilled = true,
            };
            foreach (var seg in segs.Skip(1))
            {
                switch (seg)
                {
                    case IslandSurfaceOutline.Move:
                        break; // 首点已作 StartPoint
                    case IslandSurfaceOutline.Line line:
                        figure.Segments.Add(new LineSegment { Point = ToPoint(line.To) });
                        break;
                    case IslandSurfaceOutline.Cubic cubic:
                        figure.Segments.Add(new BezierSegment
                        {
                            Point1 = ToPoint(cubic.C1),
                            Point2 = ToPoint(cubic.C2),
                            Point3 = ToPoint(cubic.To),
                        });
                        break;
                }
            }

            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            return geometry;
        }

        var outlineGeometry = BuildOutlineGeometry();
        IslandSurface.Data = outlineGeometry;
        // 发丝内缘收口：按曲面矩形裁掉 2px 描边的外侧一半（BrimDeck「画大一半、裁半」技法）。
        // 展开态同样裁——预览长出后轮廓随窗高，描边仍只留内侧
        IslandSurface.Clip = new RectangleGeometry { Rect = new global::Windows.Foundation.Rect(0, 0, width, height) };
        ApplyShadowGeometry(BuildOutlineGeometry(), BuildOutlineGeometry(), width, height);
        ApplyIslandRegion(); // 窗裁成曲面轮廓（方案 B）：弧外月牙出窗，壁纸直接可见
        IslandTrace($"outline {width}x{height} segs={outlineGeometry.Figures[0].Segments.Count} " +
            $"row={PillRow.ActualWidth}x{PillRow.ActualHeight} " +
            $"pill={PillArea.ActualWidth}x{PillArea.ActualHeight} " +
            $"stack={SurfaceStack.ActualWidth} margin={SurfaceStack.Margin} " +
            $"brand={BrandMark.Visibility}/{BrandMark.ActualWidth} " +
            $"count={CountText.Visibility} progress={IslandProgress.Visibility}/{IslandProgress.ActualWidth} " +
            $"align={PillRow.HorizontalAlignment} root={Root.ActualWidth}x{Root.ActualHeight}");

        static global::Windows.Foundation.Point ToPoint(IslandSurfaceOutline.Point p) => new(p.X, p.Y);
    }

    /// <summary>窗口 region 裁剪成岛曲面轮廓（岛灰板修复方案 B，2026-11-16）：方案 A（摘
    /// SystemBackdrop）被 CI 像素实证否定——窗矩形内曲面外的月牙区露出的是 WinUI3 窗背板
    /// （黑，白壁纸上色距 765=3×255 满值）而非壁纸，摘亚克力只是灰板换黑板。真镂空唯一路径=
    /// OS 级裁剪：SetWindowRgn 把窗裁成轮廓多边形，弧外区域物理不在窗内，壁纸直接可见（与
    /// 亚克力/背板无关）。坐标换算：轮廓 DIP→物理像素（GetDpiForWindow）+ 客户区原点在窗口
    /// 坐标的偏移（ClientToScreen − GetWindowRect）。失败（句柄未就绪/region 构建失败）保持
    /// 矩形窗=现状，不崩。展开态/换 DPI/切形态都走 UpdateSurfaceOutline 重设。</summary>
    /// <summary>最近一次成功应用的 region 几何键（窗尺寸+chrome）：SetWindowRgn 会引发
    /// AppWindow.Changed frame 回调，同键跳过防重建环；RestoreWindowRegion 清零（经典切回后
    /// 同几何也要重设，region 已被摘）。</summary>
    private (int WinW, int WinH, int ChromeW, int ChromeH, int OffX, int OffY) _lastRegionKey;

    /// <summary>region 落定回测重入护栏（ISLAND-DWM-1128）：DWM 关断塌缩窗框若在 region 应用与
    /// 回测之间才落定，清键重入一次重建；递归第二层不再展开，键留 default 交下一拍布局自愈。</summary>
    private bool _regionRealigning;

    /// <summary>region 落定探针定时器（ISLAND-DWM-1128）：塌缩异步落定，漂移即重入
    /// ApplyIslandRegion——键含 chrome+offset，漂移即重建，未漂即键命中空转。防 46078004182 式
    /// 「错位后本场景内再无重建拍」的永久 stale。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _regionSettleTimer;

    /// <summary>落定探针剩余高频拍数（ISLAND-DWM-1128 v3，nightly 46100389053 AH5d-B 三红实证）：
    /// v2 单发拍 150ms 早于塌缩落定时早退，此后本场景再无调用去量新 offset——键含 offset 也无人
    /// 触发，stale region 挂到门读。20 拍 ×150ms ≈3s 覆盖合成器迟落定。</summary>
    /// <summary>v5（nightly 46123715536 AH5d-B 第五红定谳）：高频段耗尽后探针不再停——降频
    /// 2s 一拍转 ProbeRegionHealth 常备（岛态存续期跟随，经典切回 RestoreWindowRegion 停）。
    /// 第四/第五红读数逐字节相同（Left=14 Top=3 Bottom=35 offX=3,3）证明 v4 FRAMECHANGED 无效
    /// 且第五红门读时 trace 最后 region ok=offset 3,3、settle 已 stable——OS region 在探针死后
    /// 被系统侧改写（塌缩回弹期把 region 裁成回弹客户区交集：Left=14=回弹后客户区左缘，几何唯一
    /// 自洽解释）。3s 窗一死错位挂到门读=「错位后本场景内再无重建拍」复发，健康拍补的就是这块。</summary>
    private int _regionSettleTicksLeft;

    /// <summary>v9/v10 健康拍连续失配计数（≥2 触发一次指纹探针）与指纹探针状态：一次直写直读
    /// (20,0)-(40,10) 微矩形判写入/回读层诚实性——verbatim=写入生效且回读诚实（存储面真内缩=
    /// 真回归，门照红不洗白）；读回不动=写入全死（CI 疑似系统派生 region）；其余=回读被旧帧∩
    /// 裁剪（存储面无罪）。探针烧过即 _regionReadbackProbeDone 置位、健康拍对失配静默停转
    /// （v10：三态任一判定后重建路径徒劳性已定，继续重建只烧 CPU；判语由 sticky 旁路文件
    /// 保全——46198811374 实证主 trace 64KB 删档轮转会丢早期判语，门侧空判）。</summary>
    private int _regionHealthMismatchStreak;
    private bool _regionReadbackProbeDone;

    /// <summary>v11 探针相位机：0=未烧 1=双矩形已写（待 150ms 延迟读） 2=真 region 已还原
    /// （待延迟读） 3=毕。v10 指纹 verdict=honest 被证伪为竞速假判——46208427755 trace：
    /// 矩形 (20,0)-(40,10) 写后 1ms 读回 verbatim（含 Top=0，未∩裁剪），而 3ms 前后两窗口的
    /// polygon 写入读回盒恒=写入多边形∩塌缩前客户区（339 窗 (14,3)-(332,35)=∩(14,3)-(331,35)
    /// Right 331+1 精确；206 窗 (14,3)-(199,35)=∩(14,3)-(198,35) 同）——裁剪异步毫秒级落地，
    /// 立即读回赢竞速=假 honest。相位 1/2 拆两拍取 150ms 延迟读对照锁死定律。</summary>
    private int _regionProbePhase;

    /// <summary>岛边缘 alpha 边带窗（spike/island-alpha-edge）：ULW 逐像素 alpha 环带盖住 region
    /// 硬切边。仅岛态存在，经典态隐藏；失败静默退场不扰岛体（IslandEdgeBandWindow）。</summary>
    private IslandEdgeBandWindow? _edgeBand;

    /// <summary>上次边带同步的 DPI 标度与轮廓段表：纯移动重钉（SyncEdgeBandPosition）时几何未变，
    /// 沿用缓存；首拍 region 前为空（Count=0 即跳过）。_lastBandClientPx=当前 segs 对应的客户区
    /// 物理尺寸——重钉前对表，几何变了就拒绝旧 segs（ISLAND-BOTTOM-1 脱同步守卫）。</summary>
    private double _lastBandScale = 1.0;
    private IReadOnlyList<IslandSurfaceOutline.Seg> _lastBandSegs = [];
    private (int W, int H) _lastBandClientPx;

    /// <summary>TopmostGuard 注册面：边带窗句柄与存活态。哨兵每个前台/菜单事件先钉岛窗再钉边带，
    /// 相对序（band 恒在岛正上层）才守得住——否则事件把岛钉回边带上方，内半环被岛体背板盖死
    /// （44288775018 实证）。allowed 门控含存活位：边带失败自隐期间哨兵不放行，不把空带 Show 回来。</summary>
    internal IntPtr EdgeBandHwnd => _edgeBand?.Handle ?? IntPtr.Zero;
    internal bool EdgeBandAlive => _edgeBand is { } band && band.IsAlive;

    private void ApplyIslandRegion()
    {
        if (_hwnd == IntPtr.Zero || _appWindow is null)
        {
            IslandTrace("region skipped hwnd/appWindow not ready");
            return;
        }
        try
        {
            var dpi = NativeMethods.GetDpiForWindow(_hwnd);
            if (dpi <= 0)
            {
                dpi = 96;
            }
            var scale = dpi / 96.0;
            // 轮廓尺寸量窗矩形（客户区物理像素→DIP），不取布局回调时的 ActualWidth/Height——
            // 启动期窗默认近全屏，布局回调先把 region 钉在全屏轮廓、随后 Resize 收窄时序脱节
            // （43812011171 实证：窗顶 28px 被 stale region 裁掉、GLM 面不在树），量窗=每拍都以
            // 窗矩形真相为准，收窄后 Region 跟 Resize 走。
            // DWM 关断先于几何测量（ISLAND-DWM-1128，nightly 46078004182 AH5d-B 实证）：
            // NCRENDERING DISABLED 塌缩窗框——客户区原点在窗内平移（CI 实测 offset 14,3→3,3）。
            // 旧序在 SetWindowRgn 之后才关断，region 已按旧框坐标建好且本场景内再无重建拍 →
            // 整体错位 11px（左右两缘裁进客户区，CI 暗桌面黑对黑不可见，浅壁纸真机必现）。
            // 先关断后量几何，offset 落在终帧上。
            // v6（nightly 46154272071 AH5d-B 七连红定谳）：稳定拍不再无条件写 DWM 属性——
            // CI 软件渲染下每拍 SetWindowAttribute 触发 NC 重算，系统异步把 region 裁回塌缩前
            // 客户区交集（Left=14=塌缩前 offset，宽 318=塌缩前客户宽），重建→被回写间隙空转。
            // 首建/漂移恢复拍（键不命中）保留 FRAMECHANGED + ApplyIslandDwm 强制塌缩同步；
            // 稳定拍（键命中）直接返回，不碰 DWM 属性，region 保持重建结果不被回写。
            var (chromeWidth, chromeHeight) = NativeMethods.ChromeSizePx(_hwnd);
            var windowSize = _appWindow.Size;
            var origin = new NativeMethods.POINT { X = 0, Y = 0 };
            NativeMethods.ClientToScreen(_hwnd, out origin);
            NativeMethods.GetWindowRect(_hwnd, out var window);
            var offsetX = origin.X - window.Left;
            var offsetY = origin.Y - window.Top;
            // 键并入客户区原点（ISLAND-DWM-1128 v2，nightly 46090733542 AH5d-B 复红实证）：
            // 关断塌缩异步落定，落定后窗矩形与框读数均不变（客户区 339x32 两帧同，仅原点 14,3→3,3
            // 平移）——回测重入在落定前测不到漂移，150ms 落定拍又被旧键命中早退，错位 region 永不
            // 重建。键含 offset 后任一后续拍（落定定时器/布局回调）量到新 offset 即重建。
            var key = (windowSize.Width, windowSize.Height, chromeWidth, chromeHeight, offsetX, offsetY);
            if (key == _lastRegionKey)
            {
                return; // 同几何同原点已应用（SetWindowRgn 自身触发的 frame 回调走这里，防环）
            }
            // v7（46165477731 第八红+settle wait 8 polls 定谳）：塌缩处置只在帧未塌缩时施加——
            // v6 trace 铁证「重建自我抵消」：重建拍健康探针量得 offset 3,3（已塌缩），本拍仍写
            // DWM 属性+FRAMECHANGED，SetWindowRgn(P2) 被同拍 NC 重算立即覆盖回缓存的首建 P1
            //（确定性：八连重建每次 150ms 后探针仍读 box=(14,3)-(332,35)，门侧 4s 轮询零收敛；
            // 真机 imac 不踩中=首建即塌缩后 offset 3，从无第二次 SetWindowRgn）。
            // chromeWidth>12=塌缩前框（28px）→ DWM 写+FRAMECHANGED 强塌再重量；已塌缩（≈6px
            // 无框）直接落 region 重建，重建拍零 NC churn，SetWindowRgn 结果不再自我抵消。
            if (chromeWidth > 12)
            {
                ApplyIslandDwm(true);
                // FRAMECHANGED 强制塌缩落地（ISLAND-DWM-1128 v4，46100389053+46115015469 连环红定谳）：
                // NCRENDERING DISABLED 的框塌缩由 DWM 惰性应用（实测可迟于 v3 探针 3s 窗），塌缩前量
                // offset 仍得旧框 14,3 → region 整体右移 11px 挂到门读。SWP_FRAMECHANGED 令 NC 度量
                // 当场重算（塌缩同步走完）。
                NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER
                    | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_FRAMECHANGED);
                // 塌缩同步可能改 frame：FRAMECHANGED 后重量，region 按终帧 offset 建
                (chromeWidth, chromeHeight) = NativeMethods.ChromeSizePx(_hwnd);
                windowSize = _appWindow.Size;
                origin = new NativeMethods.POINT { X = 0, Y = 0 };
                NativeMethods.ClientToScreen(_hwnd, out origin);
                NativeMethods.GetWindowRect(_hwnd, out window);
                offsetX = origin.X - window.Left;
                offsetY = origin.Y - window.Top;
                key = (windowSize.Width, windowSize.Height, chromeWidth, chromeHeight, offsetX, offsetY);
                if (key == _lastRegionKey)
                {
                    return; // FRAMECHANGED 后与已应用键同（塌缩已稳定），无需重设
                }
                if (chromeWidth > 12)
                {
                    // v8（4bbdc0d nightly 46177544929 第九红定谳）：CI（Basic Display Adapter 软件
                    // 合成）对本窗只吃第一次 SetWindowRgn——后续调用返回成功但存储 region 不变
                    //（v7 已去尽重建拍 NC churn 循环依旧：rebuild → region ok → 下拍仍读 P1，
                    // 八连重建零收敛）。唯一能落地的首设必须按终帧几何建：塌缩未落定不应用
                    // region，留探针拍等塌缩后首建（首建即终帧，永无第二次）。老系统属性写入
                    // 失败塌缩永不落=矩形窗（既有失败口径，region 本就是尽力而为的视觉裁剪）。
                    IslandTrace($"region deferred collapse pending chrome={chromeWidth}x{chromeHeight} offset={offsetX},{offsetY}");
                    ArmRegionSettleProbe();
                    return;
                }
            }
            var clientWidthDips = (windowSize.Width - chromeWidth) / scale;
            var clientHeightDips = (windowSize.Height - chromeHeight) / scale;
            var clientWidthPx = windowSize.Width - chromeWidth;
            var clientHeightPx = windowSize.Height - chromeHeight;
            var segs = IslandSurfaceOutline.Build(clientWidthDips, clientHeightDips, CapsuleIslandMath.ShoulderDips, CapsuleIslandMath.BottomRadiusDips, CapsuleIslandMath.TopRadiusDips);
            if (segs.Count == 0)
            {
                IslandTrace("region skipped empty outline");
                return;
            }
            var points = new List<NativeMethods.POINT>(segs.Count * FlattenStepsPerCubic);
            foreach (var seg in segs)
            {
                switch (seg)
                {
                    case IslandSurfaceOutline.Move move:
                        points.Add(RegionPoint(move.To, scale, offsetX, offsetY, clientWidthPx, clientHeightPx));
                        break;
                    case IslandSurfaceOutline.Line line:
                        points.Add(RegionPoint(line.To, scale, offsetX, offsetY, clientWidthPx, clientHeightPx));
                        break;
                    case IslandSurfaceOutline.Cubic cubic:
                        FlattenCubic(cubic, points, scale, offsetX, offsetY, clientWidthPx, clientHeightPx); // 起点取 points 末尾（前段终点）
                        break;
                }
            }
            if (points.Count < 3)
            {
                IslandTrace($"region skipped thin polygon points={points.Count}");
                return;
            }
            var region = NativeMethods.CreatePolygonRgn(points.ToArray(), points.Count, 2 /* WINDING */);
            if (region == IntPtr.Zero)
            {
                IslandTrace("region skipped CreatePolygonRgn failed");
                return;
            }
            if (NativeMethods.SetWindowRgn(_hwnd, region, true) == 0)
            {
                IslandTrace($"region SetWindowRgn FAILED points={points.Count}");
                NativeMethods.DeleteObject(region); // 失败自持清理（成功后 region 归系统，不可再删）
                return;
            }
            IslandTrace($"region ok points={points.Count} client={clientWidthDips:0.#}x{clientHeightDips:0.#} offset={offsetX},{offsetY}");
            _lastRegionKey = key;
            EnsureTopmostBand();
            // 关断塌缩异步落定防御：region 应用后回测 frame（chrome+客户区原点），漂移即清键重入
            // 一次重建（_regionRealigning 有界；仍漂则键留 default 交下一拍布局自愈）。
            var (chromeAfter, _) = NativeMethods.ChromeSizePx(_hwnd);
            var originAfter = new NativeMethods.POINT { X = 0, Y = 0 };
            NativeMethods.ClientToScreen(_hwnd, out originAfter);
            NativeMethods.GetWindowRect(_hwnd, out var windowAfter);
            if (chromeAfter != chromeWidth
                || originAfter.X - windowAfter.Left != offsetX
                || originAfter.Y - windowAfter.Top != offsetY)
            {
                _lastRegionKey = default;
                if (!_regionRealigning)
                {
                    _regionRealigning = true;
                    try
                    {
                        ApplyIslandRegion();
                    }
                    finally
                    {
                        _regionRealigning = false;
                    }
                }
                else
                {
                    IslandTrace("region realign still drifting, left for next layout pass");
                }
                return;
            }
            // 塌缩迟落定兜底：有界重复探针（v3）。单发拍早于落定时早退后无人再量新 offset
            //（46100389053 三红实证），改 20 拍 ×150ms，命中空转、漂移=重建并续期，到期即停。
            ArmRegionSettleProbe();
            // spike：alpha 边带随 region 同步（同一轮廓段表，GDI+ 真 AA；先钉 TOPMOST band 再插带）
            SyncEdgeBand(scale, new NativeMethods.RECT
            {
                Left = origin.X,
                Top = origin.Y,
                Right = origin.X + (windowSize.Width - chromeWidth),
                Bottom = origin.Y + (windowSize.Height - chromeHeight),
            }, segs);
        }
        catch (Exception ex)
        {
            IslandTrace($"ApplyIslandRegion FAILED\n{ex}");
        }
    }

    /// <summary>布防落定探针（v3）：重复定时器每 150ms 重入 ApplyIslandRegion，共 20 拍 ≈3s——
    /// 命中=键比较空转（几十微秒），漂移=重建且重建路径再布防续期；预算耗尽即停不常驻。
    /// 每次成功重建都调本方法（塌缩反复漂移时探针窗口随之刷新）。</summary>
    private void ArmRegionSettleProbe()
    {
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (queue is null)
        {
            return;
        }
        if (_regionSettleTimer is null)
        {
            _regionSettleTimer = queue.CreateTimer();
            _regionSettleTimer.IsRepeating = true;
            _regionSettleTimer.Tick += (_, _) =>
            {
                // v6（46154272071 七连红定谳）：高频段也走健康拍（键+bbox 双查）不再只查键——
                // 七连红实证「重建成功后 1.8s 内 region 被系统异步回写为塌缩前客户区交集」，而
                // 高频段只查键（offset/chrome/尺寸），回写不翻键，门读恰落在重建→回写→2s 健康拍
                // 的空窗里。150ms 一拍 bbox 直读：回写 ≤150ms 被抓、当拍重建，重建→被回写→再抓
                // 收敛到无 DWM 写可触发为止（v6 稳定拍零 DWM 属性写，回写源已断）。空转静默。
                if (_regionSettleTicksLeft > 0)
                {
                    _regionSettleTicksLeft--;
                }
                ApplyIslandRegion(); // v8 延后期每拍重评：塌缩落定即首建；稳定拍键早退零 NC churn
                ProbeRegionHealth(); // bbox 直读守回写（region 未应用期由下早退静默跳过）
            };
        }
        _regionSettleTicksLeft = Math.Max(_regionSettleTicksLeft, 20);
        _regionSettleTimer.Interval = _regionSettleTicksLeft > 0
            ? TimeSpan.FromMilliseconds(150)
            : TimeSpan.FromMilliseconds(2000);
        _regionSettleTimer.Start();
    }

    /// <summary>region 健康常备拍（ISLAND-DWM-1128 v5，nightly 46123715536 AH5d-B 第五红定谳）：
    /// 高频落定段（20×150ms）耗尽后以 2s 一拍常备。直读 OS region 包围盒对照当帧客户区口径
    /// （AH5d-B 门同款判据：Left/Top=客户区偏移、Bottom≤偏移+客户区高）——系统侧把 region 裁成
    /// 回弹客户区交集（第五红：trace 最后 region ok=offset 3,3 且 settle stable，门读 Left=14=
    /// 回弹后客户区左缘，唯一自洽解释）或键漂移（offset/chrome 变）任一成立即清键重建。空转
    /// 静默（2s 一拍若打 trace 会加速 island-trace.txt 的 64KB 轮转淹掉取证窗口）。</summary>
    private void ProbeRegionHealth()
    {
        if (_hwnd == IntPtr.Zero || _appWindow is null)
        {
            return;
        }
        try
        {
            var (chromeWidth, chromeHeight) = NativeMethods.ChromeSizePx(_hwnd);
            var windowSize = _appWindow.Size;
            var origin = new NativeMethods.POINT { X = 0, Y = 0 };
            NativeMethods.ClientToScreen(_hwnd, out origin);
            NativeMethods.GetWindowRect(_hwnd, out var window);
            var offsetX = origin.X - window.Left;
            var offsetY = origin.Y - window.Top;
            var key = (windowSize.Width, windowSize.Height, chromeWidth, chromeHeight, offsetX, offsetY);
            var clientHeightPx = windowSize.Height - chromeHeight;
            var box = RegionBoundingBox();
            if (box.Left == 0 && box.Top == 0 && box.Right == 0 && box.Bottom == 0)
            {
                return; // v8：region 未应用（塌缩延后期）或读失败——tick 的 ApplyIslandRegion 负责重试
            }
            var mismatch = key != _lastRegionKey
                || box.Left != offsetX
                || box.Top != offsetY
                || box.Bottom > offsetY + clientHeightPx;
            if (!mismatch)
            {
                _regionHealthMismatchStreak = 0;
                return;
            }
            _regionHealthMismatchStreak++;
            if (_regionProbePhase >= 3)
            {
                return; // v10/v11：探针矩阵已毕（三态任一）——重建徒劳性已定，静默停转（判语由 sticky 保全）
            }
            if (_regionProbePhase == 2)
            {
                var delayedBox = RegionBoundingBox();
                IslandTraceSticky($"region restored delayed box=({delayedBox.Left},{delayedBox.Top})-({delayedBox.Right},{delayedBox.Bottom})");
                _regionProbePhase = 3;
                _regionReadbackProbeDone = true;
                return;
            }
            if (_regionProbePhase == 1)
            {
                var delayedBox = RegionBoundingBox();
                IslandTraceSticky($"region probe delayed box=({delayedBox.Left},{delayedBox.Top})-({delayedBox.Right},{delayedBox.Bottom})");
                _lastRegionKey = default;
                ApplyIslandRegion(); // 还原真 region，下一拍再取其延迟读
                _regionProbePhase = 2;
                return;
            }
            if (_regionHealthMismatchStreak >= 2)
            {
                RunRegionReadbackFingerprintProbe();
            }
            IslandTrace($"region health rebuild box=({box.Left},{box.Top})-({box.Right},{box.Bottom}) expected L={offsetX} T={offsetY} B<={offsetY + clientHeightPx} offset={offsetX},{offsetY}");
            _lastRegionKey = default;
            ApplyIslandRegion();
        }
        catch (Exception ex)
        {
            IslandTrace($"region health probe FAILED\n{ex}");
        }
    }

    /// <summary>v9/v10/v11 一次指纹探针矩阵（ISLAND-DWM-1128 十一连红定谳实验）：v10 的单矩形
    /// verdict=honest 被证伪为竞速假判（写后 1ms 读回 verbatim，polygon 写后 3ms 读回即被裁）——
    /// 本版双矩形同拍写、各自立即读回，150ms 后下一拍取延迟读：帧内矩形 (30,10)-(60,20) 若
    /// 「异步∩legacy 帧」定律真则延迟读仍 verbatim（∩ 无效果）；帧外角矩形 (0,0)-(10,10) 若定律
    /// 真则延迟读变空 region（∩ 后空集）。立即 verbatim + 延迟被裁 = 定律坐实。判语双写 sticky
    /// 旁路文件（64KB 轮转免疫，46198811374 教训）；两拍后还原真 region。CI 可见扰动 ~300ms，
    /// imac 收敛路径永不触发。</summary>
    private void RunRegionReadbackFingerprintProbe()
    {
        _regionProbePhase = 1;
        IslandTraceStickyClear();
        try
        {
            var before = RegionBoundingBox();
            IslandTraceSticky($"region probe before box=({before.Left},{before.Top})-({before.Right},{before.Bottom})");
            var inside = NativeMethods.CreateRectRgn(30, 10, 60, 20);
            if (inside == IntPtr.Zero)
            {
                IslandTraceSticky("region probe skipped CreateRectRgn failed");
                _regionProbePhase = 3;
                _regionReadbackProbeDone = true;
                return;
            }
            if (NativeMethods.SetWindowRgn(_hwnd, inside, true) == 0)
            {
                NativeMethods.DeleteObject(inside); // 失败自持清理（成功后归系统，不可再删）
                IslandTraceSticky("region probe SetWindowRgn FAILED");
                _regionProbePhase = 3;
                _regionReadbackProbeDone = true;
                return;
            }
            var insideBox = RegionBoundingBox();
            IslandTraceSticky($"region probe inside-legacy immediate box=({insideBox.Left},{insideBox.Top})-({insideBox.Right},{insideBox.Bottom})");
            var corner = NativeMethods.CreateRectRgn(0, 0, 10, 10);
            if (corner == IntPtr.Zero)
            {
                IslandTraceSticky("region probe skipped corner CreateRectRgn failed");
                _regionProbePhase = 3;
                _regionReadbackProbeDone = true;
                return;
            }
            if (NativeMethods.SetWindowRgn(_hwnd, corner, true) == 0)
            {
                NativeMethods.DeleteObject(corner);
                IslandTraceSticky("region probe corner SetWindowRgn FAILED");
                _regionProbePhase = 3;
                _regionReadbackProbeDone = true;
                return;
            }
            var cornerBox = RegionBoundingBox();
            IslandTraceSticky($"region probe outside-legacy immediate box=({cornerBox.Left},{cornerBox.Top})-({cornerBox.Right},{cornerBox.Bottom})");
        }
        catch (Exception ex)
        {
            IslandTraceSticky($"region probe FAILED\n{ex}");
            _regionProbePhase = 3;
            _regionReadbackProbeDone = true;
        }
    }

    /// <summary>v10 判语旁路（轮转免疫）：指纹判语双写 island-trace-sticky.txt（只追加不轮转，
    /// 每次探针先清档防跨岛态累积）——主 island-trace.txt 的 64KB 删档轮转在 150ms 死写循环下
    /// 约 10s 就滚掉一屏，循环早期烧掉的判语到门读时已不在档（46198811374 实证）。写失败静默。</summary>
    private static void IslandTraceStickyClear()
    {
        try
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Beacon", "logs");
            Directory.CreateDirectory(dir);
            File.Delete(System.IO.Path.Combine(dir, "island-trace-sticky.txt"));
        }
        catch
        {
            // 旁路清档失败不影响主痕迹
        }
    }

    private static void IslandTraceSticky(string message)
    {
        IslandTrace(message);
        try
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Beacon", "logs");
            Directory.CreateDirectory(dir);
            File.AppendAllText(System.IO.Path.Combine(dir, "island-trace-sticky.txt"), $"{DateTimeOffset.Now:HH:mm:ss.fff} {message}\n");
        }
        catch
        {
            // 旁路写失败不影响主痕迹
        }
    }

    /// <summary>OS region 包围盒直读（窗相对坐标）：GetWindowRgn 拷出当前 region 后 GetRgnBox
    /// 读包围盒；无 region/读失败返 (0,0,0,0)（调用方按对照失败处理，探针侧静默降级不抛）。</summary>
    private (int Left, int Top, int Right, int Bottom) RegionBoundingBox()
    {
        var rgn = NativeMethods.CreateRectRgn(0, 0, 1, 1);
        if (rgn == IntPtr.Zero)
        {
            return (0, 0, 0, 0);
        }
        try
        {
            if (NativeMethods.GetWindowRgn(_hwnd, rgn) <= 0 || !NativeMethods.GetRgnBox(rgn, out var rc))
            {
                return (0, 0, 0, 0);
            }
            return (rc.Left, rc.Top, rc.Right, rc.Bottom);
        }
        finally
        {
            NativeMethods.DeleteObject(rgn);
        }
    }

    /// <summary>三次贝塞尔折线展平（GDI region 只吃多边形）：起点=已有末点，每段 Cubic 采样
    /// FlattenStepsPerCubic 步（曲线半径 7-12 DIP，24 步误差远小于 0.1 DIP，视觉连续）。</summary>
    private const int FlattenStepsPerCubic = 24;

    /// <summary>边缘 alpha 边带同步（spike/island-alpha-edge）：region 应用成功后按同一轮廓重建
    /// ULW 环带并插到岛窗正上层。边带自身任何异常静默退场（IslandEdgeBandWindow 内部也自兜），
    /// 岛体 region 边缘永远保底——spike 面不破主线。</summary>
    private void SyncEdgeBand(double scale, NativeMethods.RECT clientRect, IReadOnlyList<IslandSurfaceOutline.Seg> segs)
    {
        try
        {
            _edgeBand ??= new IslandEdgeBandWindow();
            _lastBandScale = scale; // 纯移动重钉（SyncEdgeBandPosition）复用：region 去重键无位置，
            _lastBandSegs = segs;   // 岛窗挪动不触发 ApplyIslandRegion，band 只能靠这里缓存的重钉
            _lastBandClientPx = (clientRect.Right - clientRect.Left, clientRect.Bottom - clientRect.Top);
            _edgeBand.Update(_hwnd, clientRect, scale, segs);
        }
        catch (Exception ex)
        {
            IslandTrace($"edge band sync FAILED\n{ex}");
        }
    }

    /// <summary>纯移动重钉边带（AppWindow.Changed DidPositionChange）：band 位图钉的是屏幕坐标
    /// （dst=clientRect−外扩），region 是窗相对坐标会跟窗走、band 不会——44288775018 实证：启动期
    /// 岛窗 (378,0)→(370,−31)→(378,0) 弹跳，末段回挪不触发 region 重算，band 停在旧位，环带底缘
    /// 整段压岛体黑面（黑对黑隐形）只漏 2px AA 斑，②③ 指标零收敛。几何未变，轮廓段表/DPI 沿用
    /// 上次缓存；几何已变（_lastBandClientPx 对表不符）则拒绝旧 segs、改走全量重算（ISLAND-BOTTOM-1
    /// 脱同步守卫）；band 未同步过（segs 空）则无事可做。Update 重画位图+ULW+回钉 HWND_TOP 一并完成。</summary>
    private void SyncEdgeBandPosition()
    {
        if (_appWindow is null || _lastBandSegs.Count == 0)
        {
            return;
        }
        try
        {
            var (chromeWidth, chromeHeight) = NativeMethods.ChromeSizePx(_hwnd);
            var windowSize = _appWindow.Size;
            var clientW = windowSize.Width - chromeWidth;
            var clientH = windowSize.Height - chromeHeight;
            if ((clientW, clientH) != _lastBandClientPx)
            {
                // 几何已变而 band 缓存未跟上（ISLAND-BOTTOM-1 脱同步守卫）：展开→收起当拍
                // DidSizeChange 里 ApplyIslandRegion 读 Size 可能仍旧值 → 去重键误命中 → region+band
                // 重算整跳过且无重试，随后纯移动事件若再用旧 segs 重钉，展开轮廓的空心描边就悬在
                // 收起岛底下（2026-11-24 用户真机「岛底下空白悬浮条」画像）。拒绝旧几何，走全量重算。
                IslandTrace("band reposition geometry stale → full resync");
                UpdateSurfaceOutline();
                return;
            }
            var origin = new NativeMethods.POINT { X = 0, Y = 0 };
            NativeMethods.ClientToScreen(_hwnd, out origin);
            SyncEdgeBand(_lastBandScale, new NativeMethods.RECT
            {
                Left = origin.X,
                Top = origin.Y,
                Right = origin.X + (windowSize.Width - chromeWidth),
                Bottom = origin.Y + (windowSize.Height - chromeHeight),
            }, _lastBandSegs);
        }
        catch (Exception ex)
        {
            IslandTrace($"edge band reposition FAILED\n{ex}");
        }
    }

    private static void FlattenCubic(IslandSurfaceOutline.Cubic cubic, List<NativeMethods.POINT> points, double scale, int offsetX, int offsetY, int clientWidthPx, int clientHeightPx)
    {
        if (points.Count == 0)
        {
            return;
        }
        var start = points[^1];
        var startX = (start.X - offsetX) / scale;
        var startY = (start.Y - offsetY) / scale;
        for (var i = 1; i <= FlattenStepsPerCubic; i++)
        {
            var t = (double)i / FlattenStepsPerCubic;
            var u = 1 - t;
            var x = u * u * u * startX + 3 * u * u * t * cubic.C1.X + 3 * u * t * t * cubic.C2.X + t * t * t * cubic.To.X;
            var y = u * u * u * startY + 3 * u * u * t * cubic.C1.Y + 3 * u * t * t * cubic.C2.Y + t * t * t * cubic.To.Y;
            points.Add(RegionPoint(new IslandSurfaceOutline.Point(x, y), scale, offsetX, offsetY, clientWidthPx, clientHeightPx));
        }
    }

    /// <summary>轮廓 DIP 点 → 窗相对 region 多边形点（2026-11-28 重做，BEACON-FIX-1126 病灶 B 返工）：
    /// 旧版按「左右/上下半场」方向内缩 1px，顶角弧段的点同时按 X、Y 两轴各内缩 1px——
    /// 多边形相对 XAML 画的弧在内侧斜削，24 步折线叠加方向性收缩后，顶角读成被削平/不对称
    /// （用户 2026-11-28 真机「上面的角不对」，三轮 vision 均误判对称，实为亚像素斜切）。
    /// 新口径：多边形沿轮廓中心线取整，不做方向性内缩——弧外月牙由 3px alpha 边带环盖住
    /// （band 与 region 同一 segs 生成，本就为此设计），region 只负责把弧外区域移出窗。
    /// BrimDeck 对照：WPF AllowsTransparency 无 region 面，弧线即所见；任何附加内缩是自造缺陷。</summary>
    private static NativeMethods.POINT RegionPoint(IslandSurfaceOutline.Point dip, double scale, int offsetX, int offsetY, int clientWidthPx, int clientHeightPx)
    {
        // clientWidthPx/clientHeightPx intentionally unused since the 2026-11-28
        // centerline rework (signature kept so call sites stay untouched).
        _ = clientWidthPx;
        _ = clientHeightPx;
        var px = (int)Math.Round(dip.X * scale);
        var py = (int)Math.Round(dip.Y * scale);
        return new NativeMethods.POINT
        {
            X = px + offsetX,
            Y = py + offsetY,
        };
    }

    /// <summary>岛态 DWM 属性关断（ISLAND-DWM-1128）：Win11 DWM 给每个顶层窗叠 1px 亮色边框
    /// （浅色主题取白）+ 圆角处理，画在 region 边界上——岛底两角沿 region 弧出现「外凸白弧」、
    /// 直边「白边」（2026-11-28 imac 像素实证：角弧白 255 纯白亮于壁纸 ~200，黑面上外弧 2-3px；
    /// 顶缘因窗顶出屏 4px 看不见）。BrimDeck 参照是 WPF AllowsTransparency 窗，天然不在 DWM
    /// 边框/圆角的处理面——WinUI3 窗必须逐项显式关掉才抄齐。岛态三项全关（NC 渲染停用、
    /// DONOTROUND、边框色 NONE）；经典态还原默认（系统其余窗观感不动）。失败仅 trace 不抛
    /// （老系统无此属性非致命，region+边带兜底）。region 应用成功与经典还原两处调用。</summary>
    private void ApplyIslandDwm(bool island)
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }
        try
        {
            var ncrp = island ? NativeMethods.DWMNCRP_DISABLED : NativeMethods.DWMNCRP_USEWINDOWSTYLE;
            var corner = island ? NativeMethods.DWMWCP_DONOTROUND : NativeMethods.DWMWCP_DEFAULT;
            var borderColor = island ? NativeMethods.DWMWA_COLOR_NONE : NativeMethods.DWMWA_COLOR_DEFAULT;
            var hrNcrp = NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_NCRENDERING_POLICY, ref ncrp, sizeof(int));
            var hrCorner = NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            var hrBorder = NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
            IslandTrace($"dwm chrome island={island} hr=0x{hrNcrp:X8},0x{hrCorner:X8},0x{hrBorder:X8}");
        }
        catch (Exception ex)
        {
            IslandTrace($"ApplyIslandDwm FAILED\n{ex}");
        }
    }

    /// <summary>摘窗 region 还原矩形（经典切回）：SetWindowRgn(Zero)=无裁剪；句柄未就绪跳过
    /// （经典态本就无 region）。</summary>
    private void RestoreWindowRegion()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }
        try
        {
            NativeMethods.SetWindowRgn(_hwnd, IntPtr.Zero, true);
            // 健康常备拍只属岛态（v5）：经典态无 region，拍内包围盒对照必假阳性触发重建
            _regionSettleTimer?.Stop();
            _regionSettleTicksLeft = 0;
            ApplyIslandDwm(false); // 经典态还原 DWM 默认（岛态关断的边框/圆角回场）
            _edgeBand?.Hide(); // 经典态无边带（region 摘除同步）
            _lastBandSegs = []; // 缓存一并清零：经典态残留 segs 会让 SyncEdgeBandPosition 用旧岛轮廓
                                // 走重钉（ISLAND-BOTTOM-1 经典态复现面）；Count=0 即无事可做
            _lastRegionKey = default; // 同几何再切回岛也须重设（region 已被摘，去重键不能拦）
            _regionHealthMismatchStreak = 0; // 指纹状态一并复位：再入岛态须重测（NCRENDERING
            _regionReadbackProbeDone = false; // 关断/回场翻转后回读层诚实性可能变化，不带旧判）
            _regionProbePhase = 0;
            EnsureTopmostBand();
        }
        catch (Exception ex)
        {
            IslandTrace($"RestoreWindowRegion FAILED\n{ex}");
        }
    }

    /// <summary>region 操作后重钉 TOPMOST band（43850072289 实证：SetWindowRgn 可能把窗带出
    /// TOPMOST band——岛窗 IsWindowVisible=True 却被非置顶浏览器盖住，坐标点击按 z 序落浏览器，
    /// 看板不开；同构造的 tile 未走 region 无此症）。回读 WS_EX_TOPMOST 位写 trace 供 CI 取证。</summary>
    private void EnsureTopmostBand()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        IslandTrace($"topmost reasserted exStyle=0x{NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64():X}");
    }

    /// <summary>岛软阴影（BrimDeck 技法的原生实现）：两层同轮廓剪影，逐层加粗描边模拟模糊半径、
    /// 下沉模拟投影深度。2026-11-08 实机诊断后退休：不透明剪影 + 下沉在面下叠出全宽暗带（slab），
    /// 且收起态窗高改恒 32（无落影带）后剪影层被窗口裁掉——整层恒 Collapsed，此处早退不画。
    /// 保留骨架供经典形态/未来换用真模糊时挂回，现态不参与渲染。</summary>
    private void ApplyShadowGeometry(PathGeometry nearGeometry, PathGeometry farGeometry, double width, double height)
    {
        if (IslandShadowStack.Visibility != Visibility.Visible)
        {
            return;
        }
        IslandShadowNear.Data = nearGeometry;
        IslandShadowFar.Data = farGeometry;
        IslandShadowNear.StrokeThickness = 6;
        IslandShadowFar.StrokeThickness = 14;
        IslandShadowNear.RenderTransform = new TranslateTransform { Y = 2 };
        IslandShadowFar.RenderTransform = new TranslateTransform { Y = 3 };
    }
}
