using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.ViewModels;

public partial class BudgetsPlansViewModel : ObservableObject
{
    private readonly IPlanService _planService;
    private readonly IDialogService _dialogService;
    private readonly ISettingsService _settingsService;
    private readonly IDataCacheService _dataCacheService;
    private readonly IBusyIndicatorService _busyIndicatorService;
    private readonly IFxRateService _fxRateService;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private ObservableCollection<PlannedExpense> subscriptions = new();

    [ObservableProperty]
    private ObservableCollection<PlannedExpense> recurringPlans = new();

    [ObservableProperty]
    private ObservableCollection<PlannedExpense> manualPlans = new();

    [ObservableProperty]
    private double totalMonthlySubscriptions;

    [ObservableProperty]
    private double totalMonthlyRecurringTransfers;

    [ObservableProperty]
    private double totalMonthlyCommitments;

    [ObservableProperty]
    private double totalRecurringIncome;

    [ObservableProperty]
    private double netRecurringCashflow;

    [ObservableProperty]
    private int activeSubscriptionsCount;

    [ObservableProperty]
    private int activeRecurringPlansCount;

    [ObservableProperty]
    private int activePlansCount;

    [ObservableProperty]
    private string currencySymbol = "₹";

    public BudgetsPlansViewModel(
        IPlanService planService,
        IDialogService dialogService,
        ISettingsService settingsService,
        IDataCacheService dataCacheService,
        IBusyIndicatorService busyIndicatorService,
        IFxRateService fxRateService)
    {
        _planService = planService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        _dataCacheService = dataCacheService;
        _busyIndicatorService = busyIndicatorService;
        _fxRateService = fxRateService;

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
        ApplyCachedData();
    }

    private void OnDataUpdated(DataCacheType types)
    {
        if (types.HasFlag(DataCacheType.Plans) || types.HasFlag(DataCacheType.Assets))
        {
            ApplyCachedData();
        }
    }

    private (List<PlannedExpense>? Plans, List<Asset>? Assets, string? Currency) _applied;

    private void ApplyCachedData()
    {
        // The cache replaces each list on refresh. Attach, Loaded and DataUpdated
        // can all observe the same snapshot during a single navigation.
        var snapshot = (_dataCacheService.CachedPlans,
            _dataCacheService.CachedAssets,
            _settingsService.Settings.PreferredCurrency);
        if (_applied == snapshot) return;
        _applied = snapshot;

        var plans = _dataCacheService.CachedPlans;
        if (plans != null)
        {
            Subscriptions.Clear();
            RecurringPlans.Clear();
            ManualPlans.Clear();

            var baseCurrency = _settingsService.Settings.PreferredCurrency ?? "INR";
            var assets = _dataCacheService.CachedAssets;
            var assetMap = assets?.ToDictionary(a => a.Id, a => a.Name) ?? new();
            var assetCurrencyMap = assets?.ToDictionary(a => a.Id, a => a.Currency) ?? new();

            double subTotal = 0, transferTotal = 0, recInc = 0;

            foreach (var plan in plans)
            {
                // Resolve asset names from cached assets if available
                if (!string.IsNullOrEmpty(plan.AssetId) && assetMap.TryGetValue(plan.AssetId, out var srcName))
                {
                    plan.SourceAssetName = srcName;
                }
                if (!string.IsNullOrEmpty(plan.TargetAssetId) && assetMap.TryGetValue(plan.TargetAssetId, out var tgtName))
                {
                    plan.TargetAssetName = tgtName;
                }

                // Resolve plan currency from associated asset
                string planCurrency = baseCurrency;
                if (!string.IsNullOrEmpty(plan.AssetId) && assetCurrencyMap.TryGetValue(plan.AssetId, out var aCurr) && !string.IsNullOrWhiteSpace(aCurr))
                {
                    planCurrency = aCurr;
                }

                var convertedAmount = _fxRateService.ConvertAmount(plan.Amount, planCurrency, baseCurrency);

                if (plan.IsRecurring)
                {
                    if (plan.IsTransfer)
                    {
                        RecurringPlans.Add(plan);
                        transferTotal += convertedAmount;
                    }
                    else if (plan.IsIncome)
                    {
                        recInc += convertedAmount;
                    }
                    else
                    {
                        Subscriptions.Add(plan);
                        subTotal += convertedAmount;
                    }
                }
                else
                {
                    ManualPlans.Add(plan);
                }
            }

            TotalMonthlySubscriptions = subTotal;
            TotalMonthlyRecurringTransfers = transferTotal;
            TotalMonthlyCommitments = subTotal + transferTotal;
            TotalRecurringIncome = recInc;
            NetRecurringCashflow = recInc - subTotal;
            ActiveSubscriptionsCount = Subscriptions.Count;
            ActiveRecurringPlansCount = RecurringPlans.Count;
            ActivePlansCount = Subscriptions.Count + RecurringPlans.Count;
        }
    }

    [RelayCommand]
    public async Task LoadPlansAsync()
    {
        if (_dataCacheService.CachedPlans != null)
        {
            ApplyCachedData();
            IsLoading = false;

            // Silently revalidate in background
            _ = _dataCacheService.RevalidateAsync(DataCacheType.Plans);
            return;
        }

        if (IsLoading) return;
        IsLoading = true;

        try
        {
            await _dataCacheService.GetPlansAsync();
            ApplyCachedData();
        }
        catch (Exception ex)
        {
            await _dialogService.ShowErrorAsync(ex.Message, "Error loading plans");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task DeletePlanAsync(PlannedExpense plan)
    {
        if (plan == null) return;

        var confirmed = await _dialogService.ShowConfirmationAsync(
            "Delete Plan",
            $"Are you sure you want to delete planned expense '{plan.Name}' of {CurrencySymbol}{plan.Amount:N2}?",
            "Delete",
            "Cancel");

        if (!confirmed) return;

        using (_busyIndicatorService.BeginBusy("Deleting planned expense..."))
        {
            IsLoading = true;
            try
            {
                var response = await _planService.DeletePlanAsync(plan.Id);
                if (response.Success)
                {
                    _dataCacheService.Invalidate(DataCacheType.Plans);
                    await _dialogService.ShowMessageAsync("Success", $"Plan '{plan.Name}' deleted.");
                }
                else
                {
                    await _dialogService.ShowErrorAsync(response.Error ?? "Failed to delete plan.");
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
