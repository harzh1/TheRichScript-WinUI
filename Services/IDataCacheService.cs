using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TheRichScript_WinUI.Models;

namespace TheRichScript_WinUI.Services;

[Flags]
public enum DataCacheType
{
    None = 0,
    Assets = 1,
    AssetTypes = 2,
    Transactions = 4,
    Categories = 8,
    IncomeSources = 16,
    Goals = 32,
    Debts = 64,
    Plans = 128,
    Analytics = 256,
    Contacts = 512,
    Notifications = 1024,
    All = Assets | AssetTypes | Transactions | Categories | IncomeSources | Goals | Debts | Plans | Analytics | Contacts | Notifications
}

public interface IDataCacheService
{
    // Direct synchronous accessors to current in-memory cache
    List<Asset>? CachedAssets { get; }
    List<string>? CachedAssetTypes { get; }
    List<Transaction>? CachedTransactions { get; }
    List<Category>? CachedCategories { get; }
    List<IncomeSource>? CachedIncomeSources { get; }
    List<Goal>? CachedGoals { get; }
    List<Debt>? CachedDebts { get; }
    List<PlannedExpense>? CachedPlans { get; }
    AnalyticsSummary? CachedAnalytics { get; }

    // Async SWR (Stale-While-Revalidate) methods
    Task<List<Asset>> GetAssetsAsync(bool forceRefresh = false);
    Task<List<string>> GetAssetTypesAsync(bool forceRefresh = false);
    Task<List<Transaction>> GetTransactionsAsync(bool forceRefresh = false, int limit = 200);
    Task<List<Category>> GetCategoriesAsync(bool forceRefresh = false);
    Task<List<IncomeSource>> GetIncomeSourcesAsync(bool forceRefresh = false);
    Task<List<Goal>> GetGoalsAsync(bool forceRefresh = false);
    Task<List<Debt>> GetDebtsAsync(bool forceRefresh = false);
    Task<List<PlannedExpense>> GetPlansAsync(bool forceRefresh = false);
    Task<AnalyticsSummary?> GetAnalyticsSummaryAsync(bool forceRefresh = false);

    // Warm-up & Cache Control
    Task RevalidateAsync(DataCacheType cacheTypes = DataCacheType.All, bool force = false);
    void Invalidate(DataCacheType cacheTypes);
    void ClearAll();

    // Event fired whenever fresh data is fetched into cache
    event Action<DataCacheType>? DataUpdated;
}

public class DataCacheService : IDataCacheService
{
    private readonly IAssetService _assetService;
    private readonly ITransactionService _transactionService;
    private readonly ICategoryService _categoryService;
    private readonly IIncomeSourceService _incomeSourceService;
    private readonly IGoalService _goalService;
    private readonly IDebtService _debtService;
    private readonly IPlanService _planService;
    private readonly IAnalyticsService _analyticsService;

    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _sessionVersion;

    // In-memory cache storage
    public List<Asset>? CachedAssets { get; private set; }
    public List<string>? CachedAssetTypes { get; private set; }
    public List<Transaction>? CachedTransactions { get; private set; }
    public List<Category>? CachedCategories { get; private set; }
    public List<IncomeSource>? CachedIncomeSources { get; private set; }
    public List<Goal>? CachedGoals { get; private set; }
    public List<Debt>? CachedDebts { get; private set; }
    public List<PlannedExpense>? CachedPlans { get; private set; }
    public AnalyticsSummary? CachedAnalytics { get; private set; }

    // Cache timestamps for SWR
    private DateTime _lastAssetsFetch = DateTime.MinValue;
    private DateTime _lastAssetTypesFetch = DateTime.MinValue;
    private DateTime _lastTransactionsFetch = DateTime.MinValue;
    private DateTime _lastCategoriesFetch = DateTime.MinValue;
    private DateTime _lastIncomeSourcesFetch = DateTime.MinValue;
    private DateTime _lastGoalsFetch = DateTime.MinValue;
    private DateTime _lastDebtsFetch = DateTime.MinValue;
    private DateTime _lastPlansFetch = DateTime.MinValue;
    private DateTime _lastAnalyticsFetch = DateTime.MinValue;

    private static readonly TimeSpan StaleThreshold = TimeSpan.FromSeconds(30);

    public event Action<DataCacheType>? DataUpdated;

    public DataCacheService(
        IAssetService assetService,
        ITransactionService transactionService,
        ICategoryService categoryService,
        IIncomeSourceService incomeSourceService,
        IGoalService goalService,
        IDebtService debtService,
        IPlanService planService,
        IAnalyticsService analyticsService)
    {
        _assetService = assetService;
        _transactionService = transactionService;
        _categoryService = categoryService;
        _incomeSourceService = incomeSourceService;
        _goalService = goalService;
        _debtService = debtService;
        _planService = planService;
        _analyticsService = analyticsService;
    }

    public async Task<List<Asset>> GetAssetsAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedAssets != null && DateTime.UtcNow - _lastAssetsFetch < StaleThreshold)
        {
            return CachedAssets;
        }

        if (CachedAssets != null && !forceRefresh)
        {
            // Return stale immediately, revalidate in background
            _ = RevalidateAsync(DataCacheType.Assets);
            return CachedAssets;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _assetService.GetAssetsAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedAssets = res.Data;
                _lastAssetsFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.Assets);
            }
        }
        catch { }

        return CachedAssets ?? new List<Asset>();
    }

    public async Task<List<string>> GetAssetTypesAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedAssetTypes != null && DateTime.UtcNow - _lastAssetTypesFetch < StaleThreshold)
        {
            return CachedAssetTypes;
        }

        if (CachedAssetTypes != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.AssetTypes);
            return CachedAssetTypes;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _assetService.GetAssetTypesAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedAssetTypes = res.Data;
                _lastAssetTypesFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.AssetTypes);
            }
        }
        catch { }

        return CachedAssetTypes ?? new List<string> { "BANK", "INVESTMENT", "CRYPTO", "REAL ESTATE", "CASH", "GOLD" };
    }

    public async Task<List<Transaction>> GetTransactionsAsync(bool forceRefresh = false, int limit = 200)
    {
        if (!forceRefresh && CachedTransactions != null && DateTime.UtcNow - _lastTransactionsFetch < StaleThreshold)
        {
            return CachedTransactions;
        }

        if (CachedTransactions != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.Transactions);
            return CachedTransactions;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _transactionService.GetTransactionsAsync(limit: limit);
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedTransactions = res.Data;
                _lastTransactionsFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.Transactions);
            }
        }
        catch { }

        return CachedTransactions ?? new List<Transaction>();
    }

    public async Task<List<Category>> GetCategoriesAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedCategories != null && DateTime.UtcNow - _lastCategoriesFetch < StaleThreshold)
        {
            return CachedCategories;
        }

        if (CachedCategories != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.Categories);
            return CachedCategories;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _categoryService.GetCategoriesAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedCategories = res.Data;
                _lastCategoriesFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.Categories);
            }
        }
        catch { }

        return CachedCategories ?? new List<Category>();
    }

    public async Task<List<IncomeSource>> GetIncomeSourcesAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedIncomeSources != null && DateTime.UtcNow - _lastIncomeSourcesFetch < StaleThreshold)
        {
            return CachedIncomeSources;
        }

        if (CachedIncomeSources != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.IncomeSources);
            return CachedIncomeSources;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _incomeSourceService.GetIncomeSourcesAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedIncomeSources = res.Data;
                _lastIncomeSourcesFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.IncomeSources);
            }
        }
        catch { }

        return CachedIncomeSources ?? new List<IncomeSource>();
    }

    public async Task<List<Goal>> GetGoalsAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedGoals != null && DateTime.UtcNow - _lastGoalsFetch < StaleThreshold)
        {
            return CachedGoals;
        }

        if (CachedGoals != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.Goals);
            return CachedGoals;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _goalService.GetGoalsAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedGoals = res.Data;
                _lastGoalsFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.Goals);
            }
        }
        catch { }

        return CachedGoals ?? new List<Goal>();
    }

    public async Task<List<Debt>> GetDebtsAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedDebts != null && DateTime.UtcNow - _lastDebtsFetch < StaleThreshold)
        {
            return CachedDebts;
        }

        if (CachedDebts != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.Debts);
            return CachedDebts;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _debtService.GetDebtsAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedDebts = res.Data;
                _lastDebtsFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.Debts);
            }
        }
        catch { }

        return CachedDebts ?? new List<Debt>();
    }

    public async Task<List<PlannedExpense>> GetPlansAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedPlans != null && DateTime.UtcNow - _lastPlansFetch < StaleThreshold)
        {
            return CachedPlans;
        }

        if (CachedPlans != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.Plans);
            return CachedPlans;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _planService.GetPlansAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedPlans = res.Data;
                _lastPlansFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.Plans);
            }
        }
        catch { }

        return CachedPlans ?? new List<PlannedExpense>();
    }

    public async Task<AnalyticsSummary?> GetAnalyticsSummaryAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && CachedAnalytics != null && DateTime.UtcNow - _lastAnalyticsFetch < StaleThreshold)
        {
            return CachedAnalytics;
        }

        if (CachedAnalytics != null && !forceRefresh)
        {
            _ = RevalidateAsync(DataCacheType.Analytics);
            return CachedAnalytics;
        }

        try
        {
            var sessionVersion = _sessionVersion;
            var res = await _analyticsService.GetAnalyticsSummaryAsync();
            if (sessionVersion == _sessionVersion && res.Success && res.Data != null)
            {
                CachedAnalytics = res.Data;
                _lastAnalyticsFetch = DateTime.UtcNow;
                DataUpdated?.Invoke(DataCacheType.Analytics);
            }
        }
        catch { }

        return CachedAnalytics;
    }

    public async Task RevalidateAsync(DataCacheType cacheTypes = DataCacheType.All, bool force = false)
    {
        var sessionVersion = _sessionVersion;
        await _lock.WaitAsync();
        try
        {
            if (sessionVersion != _sessionVersion) return;
            var tasks = new List<Task<DataCacheType>>();

            async Task<DataCacheType> RefreshAsync<T>(Task<T> request, DataCacheType type, Func<T, bool> apply)
            {
                var response = await request;
                return sessionVersion == _sessionVersion && apply(response) ? type : DataCacheType.None;
            }

            if (cacheTypes.HasFlag(DataCacheType.Assets) && (force || DateTime.UtcNow - _lastAssetsFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_assetService.GetAssetsAsync(), DataCacheType.Assets, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedAssets = response.Data;
                    _lastAssetsFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.AssetTypes) && (force || DateTime.UtcNow - _lastAssetTypesFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_assetService.GetAssetTypesAsync(), DataCacheType.AssetTypes, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedAssetTypes = response.Data;
                    _lastAssetTypesFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.Transactions) && (force || DateTime.UtcNow - _lastTransactionsFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_transactionService.GetTransactionsAsync(limit: 6), DataCacheType.Transactions, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedTransactions = response.Data;
                    _lastTransactionsFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.Categories) && (force || DateTime.UtcNow - _lastCategoriesFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_categoryService.GetCategoriesAsync(), DataCacheType.Categories, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedCategories = response.Data;
                    _lastCategoriesFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.IncomeSources) && (force || DateTime.UtcNow - _lastIncomeSourcesFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_incomeSourceService.GetIncomeSourcesAsync(), DataCacheType.IncomeSources, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedIncomeSources = response.Data;
                    _lastIncomeSourcesFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.Goals) && (force || DateTime.UtcNow - _lastGoalsFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_goalService.GetGoalsAsync(), DataCacheType.Goals, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedGoals = response.Data;
                    _lastGoalsFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.Debts) && (force || DateTime.UtcNow - _lastDebtsFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_debtService.GetDebtsAsync(), DataCacheType.Debts, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedDebts = response.Data;
                    _lastDebtsFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.Plans) && (force || DateTime.UtcNow - _lastPlansFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_planService.GetPlansAsync(), DataCacheType.Plans, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedPlans = response.Data;
                    _lastPlansFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (cacheTypes.HasFlag(DataCacheType.Analytics) && (force || DateTime.UtcNow - _lastAnalyticsFetch >= StaleThreshold))
            {
                tasks.Add(RefreshAsync(_analyticsService.GetAnalyticsSummaryAsync(), DataCacheType.Analytics, response =>
                {
                    if (!(response.Success && response.Data != null)) return false;
                    CachedAnalytics = response.Data;
                    _lastAnalyticsFetch = DateTime.UtcNow;
                    return true;
                }));
            }

            if (tasks.Count > 0)
            {
                var updatedTypes = (await Task.WhenAll(tasks)).Aggregate(DataCacheType.None, (all, type) => all | type);
                if (sessionVersion == _sessionVersion && updatedTypes != DataCacheType.None)
                {
                    DataUpdated?.Invoke(updatedTypes);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DataCacheService] Revalidate error: {ex.Message}");
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Invalidate(DataCacheType cacheTypes)
    {
        if (cacheTypes.HasFlag(DataCacheType.Assets)) _lastAssetsFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.AssetTypes)) _lastAssetTypesFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.Transactions)) _lastTransactionsFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.Categories)) _lastCategoriesFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.IncomeSources)) _lastIncomeSourcesFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.Goals)) _lastGoalsFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.Debts)) _lastDebtsFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.Plans)) _lastPlansFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.Analytics)) _lastAnalyticsFetch = DateTime.MinValue;
        if (cacheTypes.HasFlag(DataCacheType.Contacts)) { /* invalidate contacts */ }

        // Trigger asynchronous background revalidation for invalidated caches
        _ = RevalidateAsync(cacheTypes);
    }

    public void ClearAll()
    {
        _sessionVersion++;
        CachedAssets = null;
        CachedAssetTypes = null;
        CachedTransactions = null;
        CachedCategories = null;
        CachedIncomeSources = null;
        CachedGoals = null;
        CachedDebts = null;
        CachedPlans = null;
        CachedAnalytics = null;

        _lastAssetsFetch = DateTime.MinValue;
        _lastAssetTypesFetch = DateTime.MinValue;
        _lastTransactionsFetch = DateTime.MinValue;
        _lastCategoriesFetch = DateTime.MinValue;
        _lastIncomeSourcesFetch = DateTime.MinValue;
        _lastGoalsFetch = DateTime.MinValue;
        _lastDebtsFetch = DateTime.MinValue;
        _lastPlansFetch = DateTime.MinValue;
        _lastAnalyticsFetch = DateTime.MinValue;
    }
}
