using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Controls;

public sealed partial class OverviewMetrics : UserControl
{
    private bool _overview;
    private AnalyticsSummary? _displayed;
    private MonthlyTrendItem? _previous;
    public OverviewMetrics() => InitializeComponent();

    public void Configure(DashboardViewModel? dashboard = null)
    {
        _overview = dashboard != null;
        var tiles = new[] { PortfolioTile, IncomeTile, ExpensesTile, SavingsTile };
        var metrics = new (string Name, string Glyph, string Color, ICommand? Command)[]
        {
            ("Portfolio", "\uE8EC", "PortfolioBrush", dashboard?.NavigateToAssetsCommand),
            ("Income", "\uE896", "FlowIncomeBrush", dashboard?.NavigateToAnalyticsCommand),
            ("Expenses", "\uE898", "FlowExpenseBrush", dashboard?.NavigateToTransactionsCommand),
            ("Net savings", "\uE8D4", "FlowSavingsBrush", dashboard?.NavigateToAnalyticsCommand),
            ("Savings rate", "\uE9D2", "PortfolioBrush", null)
        };
        for (var i = 0; i < tiles.Length; i++)
        {
            var metric = metrics[i + (_overview ? 0 : 1)];
            tiles[i].Title = metric.Name;
            tiles[i].Glyph = metric.Glyph;
            tiles[i].IconBrush = (Brush)Application.Current.Resources[metric.Color];
            tiles[i].Command = metric.Command;
        }
        Show(null);
    }

    public void Show(AnalyticsSummary? data, MonthlyTrendItem? previous = null)
    {
        if (data != null && ReferenceEquals(data, _displayed) && ReferenceEquals(previous, _previous)) return;
        _previous = previous;
        _displayed = data;
        var code = data?.Currency ?? App.GetService<ISettingsService>().Settings.PreferredCurrency;
        string Money(double? amount) => amount.HasValue
            ? CountryCurrencyData.GetCurrencySymbol(code) + CountryCurrencyData.FormatAmount(amount.Value, code) : "—";
        var rate = data?.MonthIncome > 0 ? $"{data.MonthNetSavings / data.MonthIncome:P1}" : "—";
        PortfolioTile.Value = _overview ? Money(data?.TotalPortfolioValue) : Money(data?.MonthIncome);
        IncomeTile.Value = Money(_overview ? data?.MonthIncome : data?.MonthExpense);
        ExpensesTile.Value = Money(_overview ? data?.MonthExpense : data?.MonthNetSavings);
        SavingsTile.Value = _overview ? Money(data?.MonthNetSavings) : rate;
        if (!_overview)
        {
            string Change(double? amount, double? prior)
            {
                if (amount == null || prior == null) return "No comparison";
                var delta = amount.Value - prior.Value;
                if (Math.Abs(delta) < 0.005) return $"Unchanged vs {previous!.Label}";
                return $"{(delta > 0 ? "+" : "−")}{Money(Math.Abs(delta))} vs {previous!.Label}";
            }
            PortfolioTile.Subtitle = Change(data?.MonthIncome, previous?.Income);
            IncomeTile.Subtitle = Change(data?.MonthExpense, previous?.Expense);
            ExpensesTile.Subtitle = Change(data?.MonthNetSavings, previous?.NetSavings);
            SavingsTile.Subtitle = data?.MonthIncome > 0 && previous?.Income > 0
                ? $"{100 * (data.MonthNetSavings / data.MonthIncome - previous.NetSavings / previous.Income):+0.0;-0.0;0.0} pp vs {previous.Label}"
                : "No rate comparison";
            return;
        }
        PortfolioTile.Subtitle = "Current asset value";
        IncomeTile.Subtitle = "Received this month";
        ExpensesTile.Subtitle = "Spent this month";
        SavingsTile.Subtitle = data?.MonthIncome > 0 ?  $"{rate} savings rate" : "No income recorded";
    }
}
