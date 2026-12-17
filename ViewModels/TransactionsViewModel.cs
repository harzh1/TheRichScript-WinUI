using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.ViewModels;

public partial class TransactionsViewModel : ObservableObject
{
    private readonly ITransactionService _transactionService;
    private readonly ICategoryService _categoryService;
    private readonly IAssetService _assetService;
    private readonly IDialogService _dialogService;
    private readonly ISettingsService _settingsService;
    private readonly IDataCacheService _dataCacheService;
    private readonly IBusyIndicatorService _busyIndicatorService;
    private readonly IFxRateService _fxRateService;

    private List<Category>? _displayedCategories;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyTransactions))]
    private bool isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEndOfTransactions))]
    private bool isLoadingMore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEndOfTransactions))]
    private bool hasMoreTransactions;

    // Keep the existing footer in layout during refresh. Removing it clamps the
    // ScrollViewer offset when the user is at the end of the list.
    public bool ShowEndOfTransactions => !HasMoreTransactions && FilteredTransactions.Count > 0 && !IsLoadingMore;
    private bool _hasResults;
    public bool ShowEmptyTransactions => _hasResults && FilteredTransactions.Count == 0 && !IsLoading;

    [ObservableProperty]
    private int currentPage = 1;

    [ObservableProperty]
    private int pageSize = 30;

    [ObservableProperty]
    private int totalCount;

    [ObservableProperty]
    private ObservableCollection<Transaction> filteredTransactions = new();

    [ObservableProperty]
    private ObservableCollection<string> categories = new();

    public List<string> TransactionTypes { get; } = new() { "ALL", "EXPENSE", "INCOME", "TRANSFER" };

    [ObservableProperty]
    private string selectedType = "ALL";

    [ObservableProperty]
    private string selectedCategory = "ALL";

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private DateTimeOffset? startDate;

    [ObservableProperty]
    private DateTimeOffset? endDate;

    [ObservableProperty]
    private double totalIncome;

    [ObservableProperty]
    private double totalExpense;

    [ObservableProperty]
    private double netBalance;

    [ObservableProperty]
    private string currencySymbol = "₹";

    public TransactionsViewModel(
        ITransactionService transactionService,
        ICategoryService categoryService,
        IAssetService assetService,
        IDialogService dialogService,
        ISettingsService settingsService,
        IDataCacheService dataCacheService,
        IBusyIndicatorService busyIndicatorService,
        IFxRateService fxRateService)
    {
        _transactionService = transactionService;
        _categoryService = categoryService;
        _assetService = assetService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        _dataCacheService = dataCacheService;
        _busyIndicatorService = busyIndicatorService;
        _fxRateService = fxRateService;

        CurrencySymbol = _settingsService.Settings.CurrencySymbol;
        LoadCategories();
    }

    public void Attach()
    {
        _settingsService.CurrencyChanged += OnCurrencyChanged;
        _dataCacheService.DataUpdated += OnDataUpdated;
        LoadCategories();
        OnCurrencyChanged(_settingsService.Settings.PreferredCurrency);
    }

    public void Detach()
    {
        _query?.Cancel();
        _settingsService.CurrencyChanged -= OnCurrencyChanged;
        _dataCacheService.DataUpdated -= OnDataUpdated;
    }

    private void OnCurrencyChanged(string _)
    {
        CurrencySymbol = _settingsService.Settings.CurrencySymbol;
        UpdateSummaryTotals();
    }

    private void OnDataUpdated(DataCacheType types)
    {
        var authService = App.GetService<IAuthService>();
        if (authService != null && !authService.IsAuthenticated) return;

        if (types.HasFlag(DataCacheType.Categories))
        {
            LoadCategories();
        }

        if (types.HasFlag(DataCacheType.Transactions))
        {
            _ = LoadTransactionsAsync(resetPage: true);
        }
    }

    private void LoadCategories()
    {
        var cats = _dataCacheService.CachedCategories;
        if (cats != null && !ReferenceEquals(cats, _displayedCategories))
        {
            _displayedCategories = cats;
            if (Categories.Count == cats.Count + 1 && Categories.Skip(1).SequenceEqual(cats.Select(c => c.Name)))
                return;
            var selected = SelectedCategory;
            Categories.Clear();
            Categories.Add("ALL");
            foreach (var cat in cats)
            {
                Categories.Add(cat.Name);
            }
            SelectedCategory = Categories.Contains(selected) ? selected : "ALL";
        }
    }

    private void PopulateAccountDisplays(IEnumerable<Transaction> txs)
    {
        var assets = _dataCacheService.CachedAssets ?? new List<Asset>();
        var assetsMap = new Dictionary<string, string>();
        foreach (var asset in assets)
        {
            assetsMap[asset.Id] = asset.Name;
        }

        foreach (var tx in txs)
        {
            var fromName = !string.IsNullOrEmpty(tx.AssetId) && assetsMap.TryGetValue(tx.AssetId, out var fName) ? fName : "Account";
            if (tx.IsTransfer && !string.IsNullOrEmpty(tx.ToAssetId))
            {
                var toName = assetsMap.TryGetValue(tx.ToAssetId, out var tName) ? tName : "Account";
                tx.AccountDisplay = $"{fromName} → {toName}";
            }
            else
            {
                tx.AccountDisplay = fromName;
            }
        }
    }

    private CancellationTokenSource? _query;

    [RelayCommand]
    public Task LoadTransactionsAsync(bool resetPage = true) =>
        resetPage ? QueryAsync(append: false) : LoadMoreTransactionsAsync();

    [RelayCommand]
    public Task LoadMoreTransactionsAsync() =>
        _query != null || IsLoading || !HasMoreTransactions ? Task.CompletedTask : QueryAsync(append: true);

    private async Task QueryAsync(bool append, bool debounce = false)
    {
        if (!App.GetService<IAuthService>().IsAuthenticated) return;

        using var request = new CancellationTokenSource();
        var previous = _query;
        _query = request;
        previous?.Cancel();
        IsLoadingMore = append;
        IsLoading = !append && !debounce;
        try
        {
            if (debounce)
            {
                await Task.Delay(250, request.Token);
                request.Token.ThrowIfCancellationRequested();
                IsLoading = true;
            }
            var page = append ? CurrentPage + 1 : 1;
            var filters = append ? Task.CompletedTask :
                _dataCacheService.RevalidateAsync(DataCacheType.Categories | DataCacheType.Assets);
            var transactions = _transactionService.GetTransactionsAsync(
                category: SelectedCategory, type: SelectedType,
                startDate: StartDate?.UtcDateTime, endDate: EndDate?.UtcDateTime,
                page: page, limit: PageSize, search: SearchText, cancellationToken: request.Token);
            await Task.WhenAll(filters, transactions);
            request.Token.ThrowIfCancellationRequested();
            var res = await transactions;
            if (res.Success && res.Data != null)
            {
                PopulateAccountDisplays(res.Data);
                if (append)
                {
                    foreach (var tx in res.Data) FilteredTransactions.Add(tx);
                }
                else if (!FilteredTransactions.SequenceEqual(res.Data))
                    FilteredTransactions = new ObservableCollection<Transaction>(res.Data);

                _hasResults = true;
                CurrentPage = page;
                if (res.Meta != null) TotalCount = res.Meta.Total;
                HasMoreTransactions = res.Meta?.HasMore ?? res.Data.Count >= PageSize;
                UpdateSummaryTotals();
            }
            else if (append) HasMoreTransactions = false;
            else if (!string.IsNullOrEmpty(res.Error))
                await _dialogService.ShowErrorAsync(res.Error, "Error loading transactions");
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (append) HasMoreTransactions = false;
            else await _dialogService.ShowErrorAsync(ex.Message, "Error loading transactions");
        }
        finally
        {
            if (_query == request)
            {
                _query = null;
                IsLoading = IsLoadingMore = false;
                OnPropertyChanged(nameof(ShowEndOfTransactions));
                OnPropertyChanged(nameof(ShowEmptyTransactions));
            }
        }
    }

    partial void OnSelectedTypeChanged(string value) => _ = LoadTransactionsAsync(resetPage: true);
    partial void OnSelectedCategoryChanged(string value) => _ = LoadTransactionsAsync(resetPage: true);
    partial void OnSearchTextChanged(string value) => _ = QueryAsync(append: false, debounce: !string.IsNullOrEmpty(value));
    partial void OnStartDateChanged(DateTimeOffset? value) => _ = LoadTransactionsAsync(resetPage: true);
    partial void OnEndDateChanged(DateTimeOffset? value) => _ = LoadTransactionsAsync(resetPage: true);

    private void UpdateSummaryTotals()
    {
        var baseCurrency = _settingsService.Settings.PreferredCurrency ?? "INR";
        double inc = 0, exp = 0;
        foreach (var tx in FilteredTransactions)
        {
            double baseAmt;
            if (tx.BaseAmount.HasValue && tx.BaseAmount.Value > 0)
            {
                baseAmt = tx.BaseAmount.Value;
            }
            else
            {
                var txCurr = string.IsNullOrWhiteSpace(tx.Currency) ? baseCurrency : tx.Currency;
                baseAmt = _fxRateService.ConvertAmount(tx.Amount, txCurr, baseCurrency);
            }

            if (tx.IsIncome) inc += baseAmt;
            else if (tx.IsExpense) exp += baseAmt;
        }

        TotalIncome = inc;
        TotalExpense = exp;
        NetBalance = inc - exp;
    }

    [RelayCommand]
    private async Task DeleteTransactionAsync(Transaction transaction)
    {
        if (transaction == null) return;

        var confirmed = await _dialogService.ShowConfirmationAsync(
            "Delete Transaction",
            $"Are you sure you want to delete this {transaction.Type.ToLower()} of {CurrencySymbol}{transaction.Amount:N2}? The associated asset balance will be reverted.",
            "Delete",
            "Cancel");

        if (!confirmed) return;

        using (_busyIndicatorService.BeginBusy("Deleting transaction..."))
        {
            IsLoading = true;
            try
            {
                var response = await _transactionService.DeleteTransactionAsync(transaction.Id);
                if (response.Success)
                {
                    FilteredTransactions.Remove(transaction);
                    UpdateSummaryTotals();
                    _dataCacheService.Invalidate(DataCacheType.Transactions | DataCacheType.Assets | DataCacheType.Analytics);
                    await _dialogService.ShowMessageAsync("Success", "Transaction deleted and asset balance reverted successfully.");
                }
                else
                {
                    await _dialogService.ShowErrorAsync(response.Error ?? "Failed to delete transaction.");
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
