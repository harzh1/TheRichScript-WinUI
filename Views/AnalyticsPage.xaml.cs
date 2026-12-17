using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Controls;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Views;

public sealed partial class AnalyticsPage : Page
{
    public AnalyticsViewModel ViewModel { get; }
    private AnalyticsViewModel.SpendingSeries[]? _dailySeries;
    private Models.CategorySpendingSummary[]? _categoryItems;

    public AnalyticsPage()
    {
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
        InitializeComponent();
        ViewModel = App.GetService<AnalyticsViewModel>();
        DataContext = ViewModel;
        Metrics.Configure();
        Trends.ShowRates();
        Loaded += OnLoaded;
        Unloaded += (_, _) =>
        {
            ViewModel.PropertyChanged -= OnChartDataChanged;
            ViewModel.Detach();
        };
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged += OnChartDataChanged;
        ViewModel.Attach();
        await ViewModel.LoadAnalyticsDataAsync();
        if (!IsLoaded) return;
        UpdateSummary();
        UpdateDailyChart();
        UpdateCategoryChart();
    }

    private void UpdateSummary()
    {
        Metrics.Show(ViewModel.AnalyticsData, ViewModel.PreviousMonth);
        Trends.SetData(ViewModel.AnalyticsData);
    }

    private void OnChartDataChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AnalyticsViewModel.AnalyticsData) or nameof(AnalyticsViewModel.PreviousMonth)) UpdateSummary();
        if (e.PropertyName == nameof(AnalyticsViewModel.DailySpendingSeries)) UpdateDailyChart();
        if (e.PropertyName == nameof(AnalyticsViewModel.CategoryChartItems)) UpdateCategoryChart();
    }

    private void SpendingModeChanged(object sender, SelectionChangedEventArgs e)
    {
        _dailySeries = null;
        if (IsLoaded) UpdateDailyChart();
    }

    private void UpdateDailyChart()
    {
        var series = ViewModel.DailySpendingSeries;
        if (ReferenceEquals(_dailySeries, series)) return;
        var cumulative = SpendingMode.SelectedIndex == 1;
        var traces = series.Select(s =>
        {
            double running = 0;
            var amounts = cumulative ? s.Values.Select(value => running += value).ToArray() : s.Values;
            return new FinanceChart.Trace(s.Name, s.Color, amounts,
                cumulative && series.Length == 1 ? FinanceChart.Kind.Area : FinanceChart.Kind.Line);
        }).ToArray();
        DailyEmpty.Text = ViewModel.HasDailySpending ? "Select a series below" : "No spending this month";
        DailyEmpty.Visibility = traces.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        DailyChart.Visibility = traces.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        FinanceChart.Plot(DailyChart, ViewModel.SpendingDays, ViewModel.CurrencySymbol, traces);
        _dailySeries = series;
    }

    private void UpdateCategoryChart()
    {
        var items = ViewModel.CategoryChartItems;
        if (ReferenceEquals(_categoryItems, items)) return;
        CategoryEmpty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        CategoryChart.Visibility = items.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        CategoryCaption.Text = items.Length == 0 ? "Monthly expenses" :
            $"Top {items.Length}  ·  {ViewModel.FormattedTotalExpense} total";
        var labels = items.Select(c => c.CategoryName).ToArray();
        FinanceChart.Plot(CategoryChart, labels, ViewModel.CurrencySymbol,
            new FinanceChart.Trace("Spent", FinanceChart.Ink("PortfolioBrush"),
                items.Select(c => c.Amount).ToArray(), FinanceChart.Kind.HorizontalBar));
        _categoryItems = items;
    }

    private void ShowBreakdown(object sender, RoutedEventArgs e)
    {
        Breakdown.IsExpanded = true;
        Breakdown.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled });
    }

    private void MonthButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string monthStr)
        {
            ViewModel.SetMonthCommand.Execute(monthStr);
            MonthPickerDropDown.Flyout?.Hide();
        }
    }

    private void CurrentMonthButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SetCurrentMonthCommand.Execute(null);
        MonthPickerDropDown.Flyout?.Hide();
    }
}
