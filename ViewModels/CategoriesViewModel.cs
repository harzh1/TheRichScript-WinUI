using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.ViewModels;

public partial class CategoriesViewModel : ObservableObject
{
    private readonly ICategoryService _categoryService;
    private readonly IAnalyticsService _analyticsService;
    private readonly IDialogService _dialogService;
    private readonly ISettingsService _settingsService;
    private readonly IDataCacheService _dataCacheService;
    private readonly IBusyIndicatorService _busyIndicatorService;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private ObservableCollection<Category> categories = new();

    [ObservableProperty]
    private int totalCategoriesCount;

    [ObservableProperty]
    private int budgetedCategoriesCount;

    [ObservableProperty]
    private double totalMonthlyBudgetCap;

    [ObservableProperty]
    private double currentMonthSpending;

    public double BudgetUsage => TotalMonthlyBudgetCap > 0 ? CurrentMonthSpending / TotalMonthlyBudgetCap * 100 : 0;
    public double RemainingBudget => TotalMonthlyBudgetCap - CurrentMonthSpending;
    public bool HasBudgetData => _applied.Categories != null && _applied.Analytics != null;
    public IReadOnlyList<Category> MonthlyBudgets => Categories
        .Where(category => category.HasMonthlyLimit)
        .OrderByDescending(category => category.LimitPercentage)
        .ToList();

    [ObservableProperty]
    private string currencySymbol = "₹";

    public CategoriesViewModel(
        ICategoryService categoryService,
        IAnalyticsService analyticsService,
        IDialogService dialogService,
        ISettingsService settingsService,
        IDataCacheService dataCacheService,
        IBusyIndicatorService busyIndicatorService)
    {
        _categoryService = categoryService;
        _analyticsService = analyticsService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        _dataCacheService = dataCacheService;
        _busyIndicatorService = busyIndicatorService;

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
        if (types.HasFlag(DataCacheType.Categories) || types.HasFlag(DataCacheType.Analytics))
        {
            ApplyCachedData();
        }
    }

    private (List<Category>? Categories, AnalyticsSummary? Analytics, string? Currency) _applied;

    private void ApplyCachedData()
    {
        // The cache replaces each list on refresh. Attach, Loaded and DataUpdated
        // can all observe the same snapshot during a single navigation.
        var snapshot = (_dataCacheService.CachedCategories,
            _dataCacheService.CachedAnalytics,
            _settingsService.Settings.PreferredCurrency);
        if (_applied == snapshot) return;
        _applied = snapshot;

        var catList = _dataCacheService.CachedCategories;
        if (catList != null)
        {
            Categories.Clear();

            int budgetedCount = 0;
            double budgetCap = 0;
            double totalSpent = 0;

            var expensesByCategory = _dataCacheService.CachedAnalytics?.ExpensesByCategory;

            foreach (var cat in catList)
            {
                double spent = 0;
                if (expensesByCategory != null && expensesByCategory.TryGetValue(cat.Name, out var expData))
                {
                    spent = expData.Monthly;
                }

                cat.MonthlySpent = spent;
                Categories.Add(cat);

                if (cat.MonthlyLimit.HasValue && cat.MonthlyLimit.Value > 0)
                {
                    budgetedCount++;
                    budgetCap += cat.MonthlyLimit.Value;
                    totalSpent += spent;
                }
            }

            TotalCategoriesCount = catList.Count;
            BudgetedCategoriesCount = budgetedCount;
            TotalMonthlyBudgetCap = budgetCap;
            CurrentMonthSpending = totalSpent;
            OnPropertyChanged(nameof(RemainingBudget));
            OnPropertyChanged(nameof(BudgetUsage));
            OnPropertyChanged(nameof(MonthlyBudgets));
        }
        OnPropertyChanged(nameof(HasBudgetData));
    }

    [RelayCommand]
    public Task RefreshAsync() => _dataCacheService.RevalidateAsync(DataCacheType.Categories | DataCacheType.Analytics, force: true);

    [RelayCommand]
    public async Task LoadCategoriesAsync()
    {
        if (_dataCacheService.CachedCategories != null)
        {
            ApplyCachedData();
            IsLoading = false;

            // Silently revalidate in background
            _ = _dataCacheService.RevalidateAsync(DataCacheType.Categories | DataCacheType.Analytics);
            return;
        }

        if (IsLoading) return;
        IsLoading = true;

        try
        {
            var catTask = _dataCacheService.GetCategoriesAsync();
            var analyticsTask = _dataCacheService.GetAnalyticsSummaryAsync();

            await Task.WhenAll(catTask, analyticsTask);
            ApplyCachedData();
        }
        catch (Exception ex)
        {
            await _dialogService.ShowErrorAsync(ex.Message, "Error loading categories");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task DeleteCategoryAsync(Category category)
    {
        if (category == null) return;

        var confirmed = await _dialogService.ShowConfirmationAsync(
            "Delete Category",
            $"Are you sure you want to delete category '{category.Name}'? Note: If this category is linked to existing transactions or plans, deletion will be safely rejected.",
            "Delete",
            "Cancel");

        if (!confirmed) return;

        using (_busyIndicatorService.BeginBusy($"Deleting category '{category.Name}'..."))
        {
            IsLoading = true;
            try
            {
                var response = await _categoryService.DeleteCategoryAsync(category.Id);
                if (response.Success)
                {
                    _dataCacheService.Invalidate(DataCacheType.Categories);
                    await _dialogService.ShowMessageAsync("Success", $"Category '{category.Name}' deleted.");
                }
                else
                {
                    await _dialogService.ShowErrorAsync(response.Error ?? "Failed to delete category.");
                }
            }
            catch (Exception ex)
            {
                await _dialogService.ShowErrorAsync(ex.Message);
            }
            finally
            {
                IsLoading = false;
            }
        }
    }
}
