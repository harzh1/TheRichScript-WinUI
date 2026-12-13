using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.ViewModels;

public partial class AnalyticsViewModel : ObservableObject
{
    private readonly IAnalyticsService _analyticsService;
    private readonly IDialogService _dialogService;
    private readonly ISettingsService _settingsService;
    private readonly IDataCacheService _dataCacheService;

    // Curated high-contrast palette for categories & chart series
    private static readonly string[] CategoryHexPalette =
    [
        "#6366F1", // Indigo
        "#F43F5E", // Rose
        "#10B981", // Emerald Green
        "#F59E0B", // Amber
        "#06B6D4", // Cyan
        "#8B5CF6", // Purple
        "#3B82F6", // Blue
        "#F97316", // Orange
        "#14B8A6", // Teal
        "#EC4899", // Fuchsia
    ];

    // ── Observable State ──────────────────────────────────────────────

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private AnalyticsSummary? analyticsData;

    [ObservableProperty]
    private ObservableCollection<CategorySpendingSummary> categoryBreakdown = new();

    [ObservableProperty]
    private ObservableCollection<DailySpendingCategoryFilter> dailyCategoryFilters = new();

    [ObservableProperty]
    private string selectedSeriesSummary = "Total Expenses";

    [ObservableProperty]
    private DateTimeOffset selectedMonth = DateTimeOffset.Now;

    [ObservableProperty]
    private int pickerYear = DateTime.Now.Year;

    [ObservableProperty]
    private string formattedSelectedMonth = DateTime.Now.ToString("MMMM yyyy");

    [ObservableProperty]
    private string formattedTotalExpense = "";

    [ObservableProperty]
    private string dailySpendingSubtitle = string.Empty;

    [ObservableProperty]
    private string currencySymbol = "₹";

    [ObservableProperty]
    private bool hasDailySpending;

    [ObservableProperty]
    private bool hasCategoryData;

    [ObservableProperty]
    private MonthlyTrendItem? previousMonth;

    public sealed record SpendingSeries(string Name, Microsoft.UI.Xaml.Media.Brush Color, double[] Values);

    [ObservableProperty]
    private SpendingSeries[] dailySpendingSeries = [];

    [ObservableProperty]
    private string[] spendingDays = [];

    [ObservableProperty]
    private CategorySpendingSummary[] categoryChartItems = [];


    public AnalyticsViewModel(
        IAnalyticsService analyticsService,
        IDialogService dialogService,
        ISettingsService settingsService,
        IDataCacheService dataCacheService)
    {
        _analyticsService = analyticsService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        _dataCacheService = dataCacheService;

        CurrencySymbol = _settingsService.Settings.CurrencySymbol;
    }

    public void Attach()
    {
        _settingsService.CurrencyChanged += OnCurrencyChanged;
        _dataCacheService.DataUpdated += OnDataUpdated;
        OnCurrencyChanged(_settingsService.Settings.PreferredCurrency);
    }

    public void Detach()
    {
        _settingsService.CurrencyChanged -= OnCurrencyChanged;
        _dataCacheService.DataUpdated -= OnDataUpdated;
    }

    private void OnCurrencyChanged(string _)
    {
        CurrencySymbol = _settingsService.Settings.CurrencySymbol;
    }

    private void OnDataUpdated(DataCacheType types)
    {
        if (types.HasFlag(DataCacheType.Analytics) && IsCurrentMonthSelected())
        {
            var cached = _dataCacheService.CachedAnalytics;
            if (cached != null)
            {
                ApplyAnalyticsSummary(cached);
            }
        }
    }

    private bool IsCurrentMonthSelected()
    {
        var now = DateTime.Now;
        return SelectedMonth.Year == now.Year && SelectedMonth.Month == now.Month;
    }

    partial void OnSelectedMonthChanged(DateTimeOffset value)
    {
        FormattedSelectedMonth = value.ToString("MMMM yyyy");
        PickerYear = value.Year;
        _ = LoadAnalyticsDataAsync();
    }

    // ── Month Picker Commands ─────────────────────────────────────────

    [RelayCommand]
    public void PreviousYear()
    {
        PickerYear--;
    }

    [RelayCommand]
    public void NextYear()
    {
        PickerYear++;
    }

    [RelayCommand]
    public void SetMonth(string monthNumStr)
    {
        if (int.TryParse(monthNumStr, out int monthNum) && monthNum >= 1 && monthNum <= 12)
        {
            SelectedMonth = new DateTimeOffset(new DateTime(PickerYear, monthNum, 1));
            FormattedSelectedMonth = SelectedMonth.ToString("MMMM yyyy");
        }
    }

    [RelayCommand]
    public void SetCurrentMonth()
    {
        PickerYear = DateTime.Now.Year;
        SelectedMonth = DateTimeOffset.Now;
        FormattedSelectedMonth = SelectedMonth.ToString("MMMM yyyy");
    }

    // ── Category Filter Dropdown Commands ─────────────────────────────

    [RelayCommand]
    public void SelectAllCategoryFilters()
    {
        SetCategoryFilters(selectAll: true);
    }

    [RelayCommand]
    public void ResetCategoryFilters()
    {
        SetCategoryFilters(selectAll: false);
    }

    private bool _updatingFilters;

    private void SetCategoryFilters(bool selectAll)
    {
        _updatingFilters = true;
        try
        {
            foreach (var filter in DailyCategoryFilters)
                filter.IsSelected = selectAll || filter.IsTotal;
        }
        finally { _updatingFilters = false; }
        RebuildDailySpendingSeries();
    }

    // ── Data Loading ──────────────────────────────────────────────────

    private int _requestVersion;
    private DateTimeOffset _displayedMonth = DateTimeOffset.Now;
    private bool _restoringMonth;

    [RelayCommand]
    public Task RefreshAsync() => IsCurrentMonthSelected()
        ? _dataCacheService.RevalidateAsync(DataCacheType.Analytics, force: true)
        : LoadAnalyticsDataAsync();

    [RelayCommand]
    public async Task LoadAnalyticsDataAsync()
    {
        if (_restoringMonth) return;
        int version = ++_requestVersion;
        if (IsCurrentMonthSelected() && _dataCacheService.CachedAnalytics != null)
        {
            ApplyAnalyticsSummary(_dataCacheService.CachedAnalytics);
            IsLoading = false;
            _ = _dataCacheService.RevalidateAsync(DataCacheType.Analytics);
            return;
        }

        IsLoading = true;

        try
        {
            var monthQuery = SelectedMonth.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
            var response = await _analyticsService.GetAnalyticsSummaryAsync(monthQuery);
            if (version != _requestVersion) return;
            if (response.Success && response.Data != null)
            {
                ApplyAnalyticsSummary(response.Data);
                if (PreviousMonth == null && !IsCurrentMonthSelected() && SelectedMonth.Year > 1)
                {
                    // The API's six trend points end at the current month, even for older reports.
                    var prior = SelectedMonth.AddMonths(-1);
                    var comparison = await _analyticsService.GetAnalyticsSummaryAsync(
                        prior.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture));
                    if (version == _requestVersion && comparison.Success && comparison.Data is { } previous
                        && previous.Currency == response.Data.Currency)
                        PreviousMonth = new MonthlyTrendItem { Label = prior.ToString("MMM"), Income = previous.MonthIncome, Expense = previous.MonthExpense };
                }
            }
            else
            {
                await ReportLoadErrorAsync(response.Error ?? "Unable to load this month.");
            }
        }
        catch (Exception ex)
        {
            if (version == _requestVersion) await ReportLoadErrorAsync(ex.Message);
        }
        finally
        {
            if (version == _requestVersion) IsLoading = false;
        }
    }

    private async Task ReportLoadErrorAsync(string message)
    {
        // Restore the label without firing another request for the previous month.
        _restoringMonth = true;
        try { SelectedMonth = _displayedMonth; }
        finally { _restoringMonth = false; }
        await _dialogService.ShowErrorAsync(message, "Error loading analytics");
    }

    // ── Apply Data to Charts & UI ─────────────────────────────────────

    private void ApplyAnalyticsSummary(AnalyticsSummary data)
    {
        _displayedMonth = SelectedMonth;
        if (ReferenceEquals(AnalyticsData, data))
        {
            return;
        }
        var today = DateTime.Today;
        var monthsAgo = (today.Year - SelectedMonth.Year) * 12 + today.Month - SelectedMonth.Month;
        int previousIndex = data.MonthlyTrends.Count - 2 - monthsAgo;
        PreviousMonth = previousIndex >= 0 && previousIndex < data.MonthlyTrends.Count ? data.MonthlyTrends[previousIndex] : null;
        AnalyticsData = data;
        if (!string.IsNullOrWhiteSpace(data.Currency))
        {
            CurrencySymbol = CountryCurrencyData.GetCurrencySymbol(data.Currency);
        }

        FormattedTotalExpense = CurrencySymbol + CountryCurrencyData.FormatAmount(data.MonthExpense, data.Currency);

        // Build charts & components
        BuildCategoryBreakdown(data);
        BuildDailySpendingChart(data);
    }

    // ── Category Breakdown ──────────────────────────────

    private void BuildCategoryBreakdown(AnalyticsSummary data)
    {
        CategoryBreakdown.Clear();

        if (data.ExpensesByCategory == null || data.ExpensesByCategory.Count == 0)
        {
            HasCategoryData = false;
            CategoryChartItems = [];
            return;
        }

        var ordered = data.ExpensesByCategory
            .Where(kv => kv.Value.Monthly > 0)
            .OrderByDescending(kv => kv.Value.Monthly)
            .ToList();

        if (ordered.Count == 0)
        {
            HasCategoryData = false;
            CategoryChartItems = [];
            return;
        }

        HasCategoryData = true;
        double totalMonthly = ordered.Sum(kv => kv.Value.Monthly);

        for (int i = 0; i < ordered.Count; i++)
        {
            var hex = CategoryHexPalette[i % CategoryHexPalette.Length];
            var brush = HexToBrush(hex);
            var item = ordered[i];

            CategoryBreakdown.Add(new CategorySpendingSummary
            {
                CategoryName = item.Key,
                Amount = item.Value.Monthly,
                MonthlyLimit = item.Value.MonthlyLimit,
                PercentageOfTotal = totalMonthly > 0 ? (item.Value.Monthly / totalMonthly) * 100.0 : 0,
                ColorHex = hex,
                ColorBrush = brush,
            });
        }

        CategoryChartItems = CategoryBreakdown.Take(6).ToArray();
    }

    // ── Daily Spending Area Chart & Category Multi-Series ─────────────

    private void BuildDailySpendingChart(AnalyticsSummary data)
    {
        if (data.MonthDailySpending == null || !data.MonthDailySpending.Any(d => d.Expense != 0))
        {
            HasDailySpending = false;
            SelectedSeriesSummary = "No expenses";
            SpendingDays = [];
            DailySpendingSeries = [];
            DailySpendingSubtitle = string.Empty;
            DailyCategoryFilters.Clear();
            return;
        }

        HasDailySpending = true;

        // The API pads the entire month with zeroes. Keep any actual future-dated
        // transactions, but don't plot blank future days or include them in the average.
        int dayCount = data.MonthDailySpending.Count;
        if (IsCurrentMonthSelected())
        {
            int lastExpense = data.MonthDailySpending.FindLastIndex(d => d.Expense != 0) + 1;
            dayCount = Math.Min(dayCount, Math.Max(DateTime.Today.Day, lastExpense));
        }
        SpendingDays = data.MonthDailySpending.Take(dayCount).Select(d => d.Label).ToArray();

        // Calculate peak day and daily average for subtitle
        double maxExpense = 0;
        string peakDay = "1";
        double totalExpense = 0;

        for (int i = 0; i < dayCount; i++)
        {
            var item = data.MonthDailySpending[i];
            totalExpense += item.Expense;
            if (item.Expense > maxExpense)
            {
                maxExpense = item.Expense;
                peakDay = item.Label;
            }
        }

        double dailyAvg = totalExpense / dayCount;
        int decimals = CountryCurrencyData.FindCurrency(data.Currency)?.Decimals ?? 2;
        string Format(double value) => CurrencySymbol + value.ToString($"N{decimals}");
        DailySpendingSubtitle = $"Avg {Format(dailyAvg)}/day  ·  Peak {Format(maxExpense)} on day {peakDay}";
        if (IsCurrentMonthSelected())
        {
            var today = DateTime.Today;
            var estimate = dailyAvg * DateTime.DaysInMonth(today.Year, today.Month);
            DailySpendingSubtitle += $"  ·  Est. month-end {Format(estimate)}";
        }

        // Build Category Filter items
        DailyCategoryFilters.Clear();

        var totalFilter = new DailySpendingCategoryFilter
        {
            Name = "All expenses",
            ColorHex = "#DB682B",
            ColorBrush = HexToBrush("#DB682B"),
            IsTotal = true,
            IsSelected = true,
        };
        totalFilter.PropertyChanged += OnFilterPropertyChanged;
        DailyCategoryFilters.Add(totalFilter);

        // Add each category with its corresponding palette color
        if (data.ExpensesByCategory != null)
        {
            int colorIdx = 0;
            foreach (var (catName, catData) in data.ExpensesByCategory.OrderByDescending(kv => kv.Value.Monthly))
            {
                if (catData.Monthly <= 0) continue;
                var hex = CategoryHexPalette[colorIdx % CategoryHexPalette.Length];
                colorIdx++;

                var catFilter = new DailySpendingCategoryFilter
                {
                    Name = catName,
                    ColorHex = hex,
                    ColorBrush = HexToBrush(hex),
                    IsTotal = false,
                    IsSelected = false,
                };
                catFilter.PropertyChanged += OnFilterPropertyChanged;
                DailyCategoryFilters.Add(catFilter);
            }
        }

        RebuildDailySpendingSeries();
    }

    private void OnFilterPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_updatingFilters && e.PropertyName == nameof(DailySpendingCategoryFilter.IsSelected))
        {
            RebuildDailySpendingSeries();
        }
    }

    public void RebuildDailySpendingSeries()
    {
        if (AnalyticsData?.MonthDailySpending == null || AnalyticsData.MonthDailySpending.Count == 0)
        {
            DailySpendingSeries = [];
            return;
        }

        var selectedFilters = DailyCategoryFilters.Where(f => f.IsSelected).ToList();

        if (selectedFilters.Count == 0)
        {
            SelectedSeriesSummary = "No Series Selected";
            DailySpendingSeries = [];
            return;
        }

        if (selectedFilters.Count == 1)
        {
            SelectedSeriesSummary = selectedFilters[0].Name;
        }
        else
        {
            SelectedSeriesSummary = $"{selectedFilters.Count} Series Active";
        }

        var seriesList = new List<SpendingSeries>();

        foreach (var filter in selectedFilters)
        {
            double[] values;

            if (filter.IsTotal)
            {
                values = AnalyticsData.MonthDailySpending.Take(SpendingDays.Length).Select(d => d.Expense).ToArray();
            }
            else
            {
                values = AnalyticsData.MonthDailySpending.Take(SpendingDays.Length).Select(d => d.GetCategoryExpense(filter.Name)).ToArray();
            }

            seriesList.Add(new SpendingSeries(filter.Name, filter.ColorBrush, values));
        }

        DailySpendingSeries = seriesList.ToArray();
    }

    // ── Helpers ───────────────────────────────────────────────────────

    private static Microsoft.UI.Xaml.Media.SolidColorBrush HexToBrush(string hex)
    {
        hex = hex.Replace("#", "");
        byte a = 255;
        byte r = Convert.ToByte(hex.Substring(0, 2), 16);
        byte g = Convert.ToByte(hex.Substring(2, 2), 16);
        byte b = Convert.ToByte(hex.Substring(4, 2), 16);
        return new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(a, r, g, b));
    }
}
