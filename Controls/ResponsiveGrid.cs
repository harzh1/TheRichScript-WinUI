using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TheRichScript_WinUI.Controls;

// Keep the original controls, selected values, focus and bindings when a row reflows.
// Each cell corresponds to a direct Grid child, in XAML order.
public sealed class ResponsiveGrid : DependencyObject
{
    private readonly record struct Cell(int Row, int Column, int Span = 1);
    private sealed record Layout(double Below, GridLength[] Columns, Cell[] Cells, double Gap = 6);
    private sealed record Original(GridLength[] Columns, GridLength[] Rows, Cell[] Cells, double Gap);

    private static readonly GridLength Star = new(1, GridUnitType.Star);
    private static readonly GridLength Auto = GridLength.Auto;
    private static readonly Dictionary<string, Layout> Layouts = new()
    {
        ["Header"] = new(560, [Star], [new(0,0), new(1,0)], 12),
        ["Totals"] = new(640, [Star], [new(0,0), new(1,0), new(2,0)], 10),
        ["Search"] = new(470, [Star], [new(0,0), new(1,0)], 8),
        ["Fields"] = new(360, [Star], [new(0,0), new(1,0)], 12),
        ["Filters"] = new(760, [Star,Star], [new(0,0,2), new(1,0), new(1,1), new(2,0), new(2,1)], 8),
        ["History"] = new(740, [Star,Star,Auto],
            [new(1,0), new(0,0), new(2,0), new(1,1,2), new(2,1,2), new(0,1), new(0,2)], 8),
        ["Schedule"] = new(715, [Auto,Star,Star,Auto],
            [new(0,0), new(0,1), new(1,0,2), new(2,0,2), new(1,2,2), new(0,2), new(0,3)], 8),
        ["Category"] = new(460, [Star,Auto,Auto], [new(0,0), new(1,0,3), new(0,1), new(0,2)]),
        ["Budget"] = new(455, [Star,Auto], [new(0,0,2), new(1,0), new(1,1), new(2,0,2)]),
        ["Recent"] = new(355, [Star,Auto], [new(0,0,2), new(1,0), new(1,1)]),
        ["Footer"] = new(320, [Star], [new(0,0), new(1,0)], 6)
    };

    public static readonly DependencyProperty ModeProperty = DependencyProperty.RegisterAttached(
        "Mode", typeof(string), typeof(ResponsiveGrid), new PropertyMetadata(null, OnModeChanged));

    public static string GetMode(Grid grid) => (string)grid.GetValue(ModeProperty);
    public static void SetMode(Grid grid, string value) => grid.SetValue(ModeProperty, value);

    private static readonly DependencyProperty OriginalProperty = DependencyProperty.RegisterAttached(
        "Original", typeof(object), typeof(ResponsiveGrid), new PropertyMetadata(null));

    private static void OnModeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var grid = (Grid)sender;
        grid.SizeChanged -= Resize;
        if (args.NewValue != null) grid.SizeChanged += Resize;
    }

    private static void Resize(object sender, SizeChangedEventArgs args)
    {
        if (args.NewSize.Width == args.PreviousSize.Width || args.NewSize.Width <= 0) return;
        var grid = (Grid)sender;
        var layout = Layouts[GetMode(grid)];
        var original = grid.GetValue(OriginalProperty) as Original;
        var compact = args.NewSize.Width < layout.Below;
        if (compact == (original != null)) return;

        if (compact)
        {
            if (layout.Cells.Length != grid.Children.Count)
            {
                System.Diagnostics.Debug.Fail($"Check the cell count for {GetMode(grid)}.");
                return;
            }
            grid.SetValue(OriginalProperty, new Original(
                grid.ColumnDefinitions.Select(c => c.Width).ToArray(),
                grid.RowDefinitions.Select(r => r.Height).ToArray(),
                grid.Children.Cast<FrameworkElement>().Select(c => new Cell(Grid.GetRow(c), Grid.GetColumn(c), Grid.GetColumnSpan(c))).ToArray(),
                grid.RowSpacing));
        }
        else grid.ClearValue(OriginalProperty);

        var cells = compact ? layout.Cells : original!.Cells;
        grid.RowSpacing = compact ? layout.Gap : original!.Gap;
        grid.ColumnDefinitions.Clear();
        foreach (var width in compact ? layout.Columns : original!.Columns)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        grid.RowDefinitions.Clear();
        if (compact)
        {
            for (int i = cells.Max(c => c.Row); i >= 0; i--)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        else
        {
            foreach (var height in original!.Rows)
                grid.RowDefinitions.Add(new RowDefinition { Height = height });
        }
        for (int i = 0; i < cells.Length; i++)
        {
            var child = (FrameworkElement)grid.Children[i];
            Grid.SetRow(child, cells[i].Row);
            Grid.SetColumn(child, cells[i].Column);
            Grid.SetColumnSpan(child, cells[i].Span);
        }
    }
}
