using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace TheRichScript_WinUI.Controls;

// In toolbar and card headers a second line is preferable to overlapping actions.
// Measure against the actual card width, including when a sidebar changes size.
public sealed class WrapRow : Panel
{
    public double Spacing { get; set; } = 8;
    public bool Distribute { get; set; } = true;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            if (child.Visibility == Visibility.Visible)
                child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return LayoutRows(availableSize.Width, false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        LayoutRows(finalSize.Width, true);
        return finalSize;
    }

    private Size LayoutRows(double width, bool arrange)
    {
        double top = 0, widest = 0;
        for (int start = 0; start < Children.Count;)
        {
            int end = start, count = 0;
            double used = 0, height = 0;
            for (; end < Children.Count; end++)
            {
                var child = Children[end];
                if (child.Visibility == Visibility.Collapsed) continue;
                var size = child.DesiredSize;
                // XAML rounds the arranged width to physical pixels. A fractional
                // difference must not push the last button into an unmeasured row.
                if (count > 0 && used + Spacing + size.Width > width + (arrange ? 0.5 : 0)) break;
                used += (count++ == 0 ? 0 : Spacing) + size.Width;
                height = Math.Max(height, size.Height);
            }
            if (count == 0) break;
            if (top > 0) top += Spacing;
            if (arrange)
            {
                double gap = Spacing;
                if (Distribute && count > 1) gap += Math.Max(0, width - used) / (count - 1);
                double x = 0;
                for (int i = start; i < end; i++)
                {
                    var child = Children[i];
                    if (child.Visibility == Visibility.Collapsed) continue;
                    var w = Math.Min(width, child.DesiredSize.Width);
                    child.Arrange(new Rect(x, top, w, height));
                    x += w + gap;
                }
            }
            widest = Math.Max(widest, used);
            top += height;
            start = end;
        }
        return new Size(widest, top);
    }
}
