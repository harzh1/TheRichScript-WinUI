using System;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace TheRichScript_WinUI.Controls;

// Keep four metrics in a row, then wrap in pairs before the amounts become too small.
public sealed class MetricPanel : Panel
{
    private const double Gap = 12;
    private int _measuredColumns = 1;

    private int Columns(double width) => Children.Count == 3
        ? (width >= 455 ? 3 : 1)
        : (width >= 610 ? 4 : width >= 300 ? 2 : 1);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count == 0) return new Size(0, 0);

        int columns = _measuredColumns = Columns(availableSize.Width);
        int rows = (Children.Count + columns - 1) / columns;
        double width = (availableSize.Width - (columns - 1) * Gap) / columns;
        double cellHeight = 0, cellWidth = 0;
        foreach (var child in Children)
        {
            child.Measure(new Size(width, double.PositiveInfinity));
            cellHeight = Math.Max(cellHeight, child.DesiredSize.Height);
            cellWidth = Math.Max(cellWidth, child.DesiredSize.Width);
        }

        return new Size(double.IsInfinity(width) ? cellWidth * columns + Gap * (columns - 1) : availableSize.Width,
                        cellHeight * rows + Gap * (rows - 1));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0) return finalSize;

        int columns = _measuredColumns;
        int rows = (Children.Count + columns - 1) / columns;
        double width = (finalSize.Width - (columns - 1) * Gap) / columns;
        double height = Math.Max(0, (finalSize.Height - (rows - 1) * Gap) / rows);
        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].Arrange(new Rect(i % columns * (width + Gap), i / columns * (height + Gap), width, height));
        }
        return finalSize;
    }
}
