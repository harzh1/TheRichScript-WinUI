using System.Runtime.CompilerServices;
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

    private sealed record PlotState(string[] Labels, string Unit, Trace[] Traces, LinearAxis Scale,
        Samples Keys, Samples[] Values);
    private static readonly ConditionalWeakTable<Chart, PlotState> Plots = new();

    private static bool SameSeries(Trace a, Trace b) =>
        a.Style == b.Style && a.Name == b.Name &&
        (ReferenceEquals(a.Color, b.Color) || a.Color is SolidColorBrush x && b.Color is SolidColorBrush y && x.Color == y.Color);

    // Use the card's surface and theme foreground. The plot itself has no extra panel.
    internal static void Plot(Chart chart, string[] labels, string unit, params Trace[] traces)
    {
        Plots.TryGetValue(chart, out var previous);
        if (labels.Length == 0 || traces.Length == 0)
        {
            Plots.Remove(chart);
            chart.Series.Clear();
            chart.Axes.Clear();
            chart.Data.Clear();
            ToolTipService.SetToolTip(chart, null);
            AutomationProperties.SetHelpText(chart, string.Empty);
            return;
        }
        bool reuse = previous != null && previous.Labels.Length == labels.Length &&
            previous.Traces.Length == traces.Length &&
            previous.Traces.Zip(traces, SameSeries).All(same => same);
        bool sameLabels = reuse && labels.SequenceEqual(previous!.Labels);
        if (sameLabels && previous!.Unit == unit &&
            previous.Traces.Zip(traces, (a, b) => a.Values.SequenceEqual(b.Values)).All(same => same))
            return;

        var scale = reuse ? previous!.Scale : new LinearAxis { ShowTickMarks = false, GridLines = GridLines.Major };
        var low = Math.Min(0, traces.Min(t => t.Values.Min()));
        var high = Math.Max(0, traces.Max(t => t.Values.Max()));
        var step = NiceStep(Math.Max(0.0001, high - low) / 4);
        if (unit == "count") step = Math.Ceiling(step);
        var min = Math.Floor(low / step) * step;
        var max = high == low ? 1 : Math.Ceiling(high / step) * step;
        if (min > scale.Maximum) scale.Maximum = max;
        scale.Minimum = min;
        scale.Maximum = max;
        scale.Spacing = high == low && unit != "count" ? 0.25 : step;

        if (reuse)
        {
            if (!sameLabels) previous!.Keys.ItemsSource = labels;
            for (int i = 0; i < traces.Length; i++)
                if (!previous!.Traces[i].Values.SequenceEqual(traces[i].Values))
                    previous.Values[i].ItemsSource = traces[i].Values;
            Plots.AddOrUpdate(chart, previous! with { Labels = labels, Unit = unit, Traces = traces });
        }
        else
        {
            chart.Series.Clear();
            chart.Axes.Clear();
            chart.Data.Clear();
            chart.ShowLegend = false;
            bool horizontal = traces[0].Style == Kind.HorizontalBar;
            var names = new CategoryAxis { ShowTickMarks = false, GridLines = GridLines.None };
            var sources = new List<Samples>();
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
                sources.Add(samples);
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
            Plots.AddOrUpdate(chart, new(labels, unit, traces, scale, keys, sources.ToArray()));
        }

        if (labels.Length <= 8)
        {
            var lines = labels.Select((label, i) => label + "    " +
                string.Join("    ", traces.Select(t => unit switch
                {
                    "%" => $"{t.Name}  {t.Values[i]:N1}%",
                    "count" => $"{t.Name}  {t.Values[i]:N0}",
                    _ => $"{t.Name}  {unit}{t.Values[i]:N2}"
                })));
            var summary = string.Join(Environment.NewLine, lines);
            ToolTipService.SetToolTip(chart, summary);
            AutomationProperties.SetHelpText(chart, summary);
        }
        else
        {
            ToolTipService.SetToolTip(chart, null);
            AutomationProperties.SetHelpText(chart, string.Empty);
        }
        if (previous == null && chart.IsLoaded && AnimationSettings.AnimationsEnabled)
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
