using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Charts;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;
using Samples = Microsoft.UI.Xaml.Controls.Charts.Samples;

namespace TheRichScript_WinUI.Controls;

internal static class FinanceChart
{
    internal enum Kind { Line, Area, HorizontalBar }
    internal sealed record Trace(string Name, Brush Color, double[] Values, Kind Style = Kind.Line);

    internal static SolidColorBrush Ink(string resource) => (SolidColorBrush)Application.Current.Resources[resource];

    // Use the card's surface and theme foreground. The plot itself has no extra panel.
    internal static void Plot(Chart chart, string[] labels, string unit, params Trace[] traces)
    {
        chart.Series.Clear();
        chart.Axes.Clear();
        chart.Data.Clear();
        chart.ShowLegend = false;
        ToolTipService.SetToolTip(chart, null);
        if (labels.Length == 0 || traces.Length == 0) return;

        bool horizontal = traces[0].Style == Kind.HorizontalBar;
        var names = new CategoryAxis { ShowTickMarks = false, GridLines = GridLines.None };
        var scale = new LinearAxis { ShowTickMarks = false, GridLines = GridLines.Major };
        var low = Math.Min(0, traces.Min(t => t.Values.Min()));
        var high = Math.Max(0, traces.Max(t => t.Values.Max()));
        var step = NiceStep(Math.Max(0.0001, high - low) / 4);
        scale.Minimum = Math.Floor(low / step) * step;
        scale.Maximum = high == low ? 1 : Math.Ceiling(high / step) * step;
        scale.Spacing = high == low ? 0.25 : step;
        foreach (var axis in new CartesianAxis[] { names, scale })
        {
            axis.AxisLineBrush = chart.BorderBrush;
            axis.GridLineMajorBrush = chart.BorderBrush;
            axis.TickLabelBrush = chart.Foreground;
        }

        chart.Axes.Add(names);
        chart.Axes.Add(scale);
        var keys = new Samples { ItemsSource = labels };
        chart.Data.Add(keys);
        foreach (var trace in traces)
        {
            var samples = new Samples { ItemsSource = trace.Values };
            chart.Data.Add(samples);
            CartesianSeries series = trace.Style switch
            {
                Kind.HorizontalBar => new BarSeries { Orientation = BarOrientation.Horizontal, Fill = trace.Color },
                Kind.Area => new AreaSeries { Fill = Translucent((SolidColorBrush)trace.Color) },
                _ => new LineSeries()
            };
            series.Title = trace.Name;
            series.XAxis = names;
            series.YAxis = scale;
            series.XValues = keys;
            series.YValues = samples;
            series.Stroke = trace.Color;
            series.StrokeThickness = horizontal ? 1 : 2.5;
            series.ShowDataMarkers = !horizontal && labels.Length == 1;
            chart.Series.Add(series);
        }

        if (labels.Length <= 8)
        {
            var lines = labels.Select((label, i) => label + "    " +
                string.Join("    ", traces.Select(t => unit == "%" ? $"{t.Name}  {t.Values[i]:N1}%" : $"{t.Name}  {unit}{t.Values[i]:N2}")));
            var summary = string.Join(Environment.NewLine, lines);
            ToolTipService.SetToolTip(chart, summary);
            AutomationProperties.SetHelpText(chart, summary);
        }
        if (chart.IsLoaded && AnimationSettings.AnimationsEnabled)
        {
            var visual = ElementCompositionPreview.GetElementVisual(chart);
            var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
            animation.Duration = TimeSpan.FromMilliseconds(160);
            animation.InsertKeyFrame(0, 0);
            animation.InsertKeyFrame(1, 1);
            visual.StartAnimation("Opacity", animation);
        }
    }

    private static readonly UISettings AnimationSettings = new();

    private static SolidColorBrush Translucent(SolidColorBrush ink)
    {
        var color = ink.Color;
        color.A = 64;
        return new SolidColorBrush(color);
    }

    private static double NiceStep(double step)
    {
        var scale = Math.Pow(10, Math.Floor(Math.Log10(step)));
        var mantissa = step / scale;
        return scale * (mantissa <= 1 ? 1 : mantissa <= 2 ? 2 : mantissa <= 2.5 ? 2.5 : mantissa <= 5 ? 5 : 10);
    }
}
