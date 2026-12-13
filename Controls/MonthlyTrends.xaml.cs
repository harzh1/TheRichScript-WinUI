using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.Controls;

public sealed partial class MonthlyTrends : UserControl
{
    private AnalyticsSummary? _summary;
    private bool _dirty, _queued, _visible;

    public MonthlyTrends()
    {
        InitializeComponent();
        EffectiveViewportChanged += (_, e) =>
        {
            _visible = e.EffectiveViewport.Width > 0 && e.EffectiveViewport.Height > 0;
            Schedule();
        };
        Loaded += (_, _) => Schedule();
    }

    private bool _rates;

    public void ShowRates()
    {
        _rates = true;
        NetTitle.Text = "Savings rate";
        NetLegend.Text = "Percent";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(NetChart, "Monthly savings rate in percent");
        CashDetails.Visibility = Visibility.Visible;
    }

    private void ExpandDetails(Expander sender, ExpanderExpandingEventArgs args) => UpdateDetails();

    private void UpdateDetails()
    {
        DetailRows.Children.Clear();
        if (_summary == null) return;
        var code = _summary.Currency;
        string Money(double n) => CountryCurrencyData.GetCurrencySymbol(code) + CountryCurrencyData.FormatAmount(n, code);
        void Row(params string[] values)
        {
            var grid = new Grid { ColumnSpacing = 8 };
            for (int i = 0; i < values.Length; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 ? 0.7 : 1, GridUnitType.Star) });
                var cell = new TextBlock { Text = values[i], FontSize = 12,
                    TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right, TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
            DetailRows.Children.Add(grid);
        }
        Row("Month", "Income", "Expenses", "Net savings", "Savings rate");
        foreach (var m in _summary.MonthlyTrends.TakeLast(Range.SelectedIndex == 0 ? 3 : 6))
            Row(m.Label, Money(m.Income), Money(m.Expense), Money(m.NetSavings), m.Income > 0 ? $"{m.NetSavings / m.Income:P1}" : "—");
    }

    public void SetData(AnalyticsSummary? summary)
    {
        if (ReferenceEquals(_summary, summary)) return;
        if (_summary != null && summary != null && _summary.Currency == summary.Currency
            && _summary.MonthlyTrends.Count == summary.MonthlyTrends.Count
            && _summary.MonthlyTrends.Zip(summary.MonthlyTrends).All(pair =>
                pair.First.Label == pair.Second.Label && pair.First.Income == pair.Second.Income
                && pair.First.Expense == pair.Second.Expense)) return;
        _summary = summary;
        _dirty = true;
        Schedule();
    }

    private void RangeChanged(object sender, SelectionChangedEventArgs args)
    {
        _dirty = true;
        Schedule();
    }

    private void Schedule()
    {
        if (!IsLoaded || !_visible || !_dirty || _queued || _summary == null) return;
        _queued = DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _queued = false;
            if (!IsLoaded || !_visible || _summary == null) return;
            Render(_summary);
            _dirty = false;
        });
    }

    private void Render(AnalyticsSummary summary)
    {
        var months = summary.MonthlyTrends.TakeLast(Range.SelectedIndex == 0 ? 3 : 6).ToArray();
        var unit = CountryCurrencyData.GetCurrencySymbol(summary.Currency);
        var labels = months.Select(m => m.Label).ToArray();
        var income = months.Select(m => m.Income).ToArray();
        var expenses = months.Select(m => m.Expense).ToArray();
        var savings = months.Select(m => m.NetSavings).ToArray();
        bool active = months.Any(m => m.Income != 0 || m.Expense != 0);
        Period.Text = months.Length == 0 ? "" : $"{labels[0]} – {labels[^1]}  ·  {summary.Currency}";
        FlowCaption.Text = $"Monthly income and expenses · {summary.Currency}";
        NetCaption.Text = active ? $"Period total   {unit}{CountryCurrencyData.FormatAmount(savings.Sum(), summary.Currency)}" : "Income less expenses";
        FlowEmpty.Visibility = NetEmpty.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        FlowChart.Visibility = NetChart.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        if (_rates && CashDetails.IsExpanded) UpdateDetails();
        if (_rates && !active) NetCaption.Text = "Net savings as a share of income";
        if (!active) return;
        FinanceChart.Plot(FlowChart, labels, unit,
            new FinanceChart.Trace("Income", FinanceChart.Ink("FlowIncomeBrush"), income),
            new FinanceChart.Trace("Expenses", FinanceChart.Ink("FlowExpenseBrush"), expenses));
        if (_rates)
        {
            // A zero-income month has no defined rate. Do not display it as zero savings.
            var valid = months.Where(m => m.Income > 0).ToArray();
            NetCaption.Text = valid.Length == months.Length ? "Net savings as a share of income" : "Only months with income";
            NetEmpty.Text = "No income in this period";
            NetEmpty.Visibility = valid.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            NetChart.Visibility = valid.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            FinanceChart.Plot(NetChart, valid.Select(m => m.Label).ToArray(), "%",
                new FinanceChart.Trace("Rate", FinanceChart.Ink("FlowSavingsBrush"),
                    valid.Select(m => m.NetSavings / m.Income * 100).ToArray()));
            return;
        }
        FinanceChart.Plot(NetChart, labels, unit,
            new FinanceChart.Trace("Savings", FinanceChart.Ink("FlowSavingsBrush"), savings, FinanceChart.Kind.Area));
    }
}
