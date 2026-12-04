using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls; // Panel 基类在此命名空间（WinUI 3）

namespace Beacon.App.Components;

/// <summary>
/// 横向折行面板（NARROW-PANE-1204）：WinUI 3 无 WrapPanel（nightly 47306004565 实证
/// error CS0246: 'WrapPanel' could not be found），而横排 StackPanel 在列宽收窄时溢出即静默
/// 裁切——能力卡 chip 组装得下时仍是一行（宽窗观感与横排一致），装不下时按 Gap 折到下一行。
/// 只服务于设置页能力卡的 chip 组，不做虚拟化/通用容器语义。
/// </summary>
public sealed class WrapRowPanel : Panel
{
    /// <summary>chip 间距（原横排 StackPanel 的 Spacing=6 同口径，折行也带纵距）。</summary>
    public double Gap { get; set; }

    protected override global::Windows.Foundation.Size MeasureOverride(global::Windows.Foundation.Size availableSize)
    {
        var limit = availableSize.Width;
        double rowWidth = 0, rowHeight = 0, totalWidth = 0, totalHeight = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            if (child.Visibility == Visibility.Collapsed)
            {
                continue;
            }
            child.Measure(availableSize); // WinUI 3 Measure 返回 void，读数走 DesiredSize
            var desired = child.DesiredSize;
            double needed = rowWidth > 0 ? rowWidth + Gap + desired.Width : desired.Width;
            if (rowWidth > 0 && needed > limit)
            {
                totalWidth = Math.Max(totalWidth, rowWidth);
                totalHeight += rowHeight + Gap;
                rowWidth = desired.Width;
                rowHeight = desired.Height;
            }
            else
            {
                rowWidth = needed;
                rowHeight = Math.Max(rowHeight, desired.Height);
            }
        }
        if (rowWidth > 0)
        {
            totalWidth = Math.Max(totalWidth, rowWidth);
            totalHeight += rowHeight;
        }
        return new global::Windows.Foundation.Size(totalWidth, totalHeight);
    }

    protected override global::Windows.Foundation.Size ArrangeOverride(global::Windows.Foundation.Size finalSize)
    {
        var limit = finalSize.Width;
        double x = 0, y = 0, rowWidth = 0, rowHeight = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            if (child.Visibility == Visibility.Collapsed)
            {
                continue;
            }
            var desired = child.DesiredSize;
            double needed = rowWidth > 0 ? rowWidth + Gap + desired.Width : desired.Width;
            if (rowWidth > 0 && needed > limit)
            {
                x = 0;
                y += rowHeight + Gap;
                rowWidth = 0;
                rowHeight = 0;
            }
            child.Arrange(new global::Windows.Foundation.Rect(x, y, desired.Width, desired.Height));
            x += desired.Width + Gap;
            rowWidth = Math.Max(rowWidth, x);
            rowHeight = Math.Max(rowHeight, desired.Height);
        }
        return new global::Windows.Foundation.Size(finalSize.Width, y + rowHeight);
    }
}