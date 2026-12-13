using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Dialogs;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Views;

public sealed partial class BudgetsPlansPage : Page
{
    public BudgetsPlansViewModel ViewModel { get; }

    public BudgetsPlansPage()
    {
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
        InitializeComponent();
        ViewModel = App.GetService<BudgetsPlansViewModel>();
        DataContext = ViewModel;
        Loaded += (_, _) => ViewModel.Attach();
        Unloaded += (_, _) => ViewModel.Detach();

        Loaded += BudgetsPlansPage_Loaded;
    }

    private async void BudgetsPlansPage_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadPlansAsync();
    }

    private async void AddSubscription_Click(object sender, RoutedEventArgs e)
    {
        var dataCache = App.GetService<IDataCacheService>();
        var planService = App.GetService<IPlanService>();
        var dialogService = App.GetService<IDialogService>();
        var busy = App.GetService<IBusyIndicatorService>();

        List<Asset> assets = dataCache?.CachedAssets ?? (await App.GetService<IAssetService>().GetAssetsAsync()).Data ?? new();
        List<string> cats = dataCache?.CachedCategories?.Select(c => c.Name).ToList() ?? (await App.GetService<ICategoryService>().GetCategoriesAsync()).Data?.Select(c => c.Name).ToList() ?? new();

        var dialog = new AddSubscriptionDialog(assets, cats)
        {
            XamlRoot = this.XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && dialog.Result != null)
        {
            using (busy?.BeginBusy("Creating subscription..."))
            {
                var createResp = await planService.CreatePlanAsync(dialog.Result);
                if (createResp.Success)
                {
                    dataCache?.Invalidate(DataCacheType.Plans);
                    await ViewModel.LoadPlansAsync();
                }
                else
                {
                    await dialogService.ShowErrorAsync(createResp.Error ?? "Failed to create subscription.");
                }
            }
        }
    }

    private async void AddRecurringPlan_Click(object sender, RoutedEventArgs e)
    {
        var dataCache = App.GetService<IDataCacheService>();
        var planService = App.GetService<IPlanService>();
        var dialogService = App.GetService<IDialogService>();
        var busy = App.GetService<IBusyIndicatorService>();

        List<Asset> assets = dataCache?.CachedAssets ?? (await App.GetService<IAssetService>().GetAssetsAsync()).Data ?? new();
        List<string> cats = dataCache?.CachedCategories?.Select(c => c.Name).ToList() ?? (await App.GetService<ICategoryService>().GetCategoriesAsync()).Data?.Select(c => c.Name).ToList() ?? new();

        var dialog = new AddRecurringPlanDialog(assets, cats)
        {
            XamlRoot = this.XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && dialog.Result != null)
        {
            using (busy?.BeginBusy("Creating recurring plan..."))
            {
                var createResp = await planService.CreatePlanAsync(dialog.Result);
                if (createResp.Success)
                {
                    dataCache?.Invalidate(DataCacheType.Plans);
                    await ViewModel.LoadPlansAsync();
                }
                else
                {
                    await dialogService.ShowErrorAsync(createResp.Error ?? "Failed to create recurring plan.");
                }
            }
        }
    }

    private async void EditSubscription_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is PlannedExpense plan)
        {
            var dataCache = App.GetService<IDataCacheService>();
            var planService = App.GetService<IPlanService>();
            var dialogService = App.GetService<IDialogService>();
            var busy = App.GetService<IBusyIndicatorService>();

            List<Asset> assets = dataCache?.CachedAssets ?? (await App.GetService<IAssetService>().GetAssetsAsync()).Data ?? new();
            List<string> cats = dataCache?.CachedCategories?.Select(c => c.Name).ToList() ?? (await App.GetService<ICategoryService>().GetCategoriesAsync()).Data?.Select(c => c.Name).ToList() ?? new();

            var dialog = new AddSubscriptionDialog(assets, cats, existingPlan: plan)
            {
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && dialog.Result != null)
            {
                using (busy?.BeginBusy("Updating subscription..."))
                {
                    var updateReq = new UpdatePlanRequest
                    {
                        Name = dialog.Result.Name,
                        Amount = dialog.Result.Amount,
                        AssetId = dialog.Result.AssetId,
                        TargetAssetId = null,
                        Category = dialog.Result.Category,
                        TxType = "EXPENSE",
                        Frequency = dialog.Result.Frequency,
                        NextDueDate = dialog.Result.NextDueDate
                    };

                    var updateResp = await planService.UpdatePlanAsync(plan.Id, updateReq);
                    if (updateResp.Success)
                    {
                        dataCache?.Invalidate(DataCacheType.Plans);
                        await ViewModel.LoadPlansAsync();
                    }
                    else
                    {
                        await dialogService.ShowErrorAsync(updateResp.Error ?? "Failed to update subscription.");
                    }
                }
            }
        }
    }

    private async void EditRecurringPlan_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is PlannedExpense plan)
        {
            var dataCache = App.GetService<IDataCacheService>();
            var planService = App.GetService<IPlanService>();
            var dialogService = App.GetService<IDialogService>();
            var busy = App.GetService<IBusyIndicatorService>();

            List<Asset> assets = dataCache?.CachedAssets ?? (await App.GetService<IAssetService>().GetAssetsAsync()).Data ?? new();
            List<string> cats = dataCache?.CachedCategories?.Select(c => c.Name).ToList() ?? (await App.GetService<ICategoryService>().GetCategoriesAsync()).Data?.Select(c => c.Name).ToList() ?? new();

            var dialog = new AddRecurringPlanDialog(assets, cats, existingPlan: plan)
            {
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && dialog.Result != null)
            {
                using (busy?.BeginBusy("Updating recurring plan..."))
                {
                    var updateReq = new UpdatePlanRequest
                    {
                        Name = dialog.Result.Name,
                        Amount = dialog.Result.Amount,
                        AssetId = dialog.Result.AssetId,
                        TargetAssetId = dialog.Result.TargetAssetId,
                        Category = dialog.Result.Category,
                        TxType = "TRANSFER",
                        Frequency = dialog.Result.Frequency,
                        NextDueDate = dialog.Result.NextDueDate
                    };

                    var updateResp = await planService.UpdatePlanAsync(plan.Id, updateReq);
                    if (updateResp.Success)
                    {
                        dataCache?.Invalidate(DataCacheType.Plans);
                        await ViewModel.LoadPlansAsync();
                    }
                    else
                    {
                        await dialogService.ShowErrorAsync(updateResp.Error ?? "Failed to update recurring plan.");
                    }
                }
            }
        }
    }

    private async void DeletePlan_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is PlannedExpense plan)
        {
            await ViewModel.DeletePlanCommand.ExecuteAsync(plan);
        }
    }

    private bool _reviewing;

    private async void ProcessDueTransfers_Click(object sender, RoutedEventArgs e)
    {
        if (_reviewing) return;
        _reviewing = true;
        var plans = App.GetService<IPlanService>();
        var dialogs = App.GetService<IDialogService>();
        var busy = App.GetService<IBusyIndicatorService>();
        var cache = App.GetService<IDataCacheService>();
        try
        {
            List<string> due;
            using (busy.BeginBusy("Checking due schedules…"))
            {
                var planRequest = plans.GetPlansAsync();
                var goalRequest = App.GetService<IGoalService>().GetGoalsAsync();
                var assetRequest = App.GetService<IAssetService>().GetAssetsAsync();
                await Task.WhenAll(planRequest, goalRequest, assetRequest);
                var schedules = await planRequest;
                var goals = await goalRequest;
                var accounts = await assetRequest;
                if (!schedules.Success || schedules.Data == null || !goals.Success || goals.Data == null ||
                    !accounts.Success || accounts.Data == null)
                    throw new InvalidOperationException("Cannot verify due schedules. Refresh and try again.");
                due = ScheduleReview.Describe(schedules.Data, goals.Data, accounts.Data, DateTime.UtcNow);
            }
            if (!IsLoaded) return;
            if (due.Count == 0)
            {
                await dialogs.ShowMessageAsync("Scheduled transactions", "No schedules are due right now.");
                return;
            }

            var review = new ContentDialog
            {
                Title = "Review due schedules",
                XamlRoot = XamlRoot,
                RequestedTheme = ActualTheme,
                Content = new ScrollViewer
                {
                    MaxHeight = 340,
                    Content = new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Text = "This will post all due transactions, including missed payments and automatic goal deposits. " +
                               "The server checks what is due again when you confirm.\n\n" + string.Join("\n\n", due)
                    }
                },
                PrimaryButtonText = "Process all due",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };
            if (await review.ShowAsync() != ContentDialogResult.Primary || !IsLoaded) return;

            using (busy.BeginBusy("Processing due schedules…"))
            {
                try
                {
                    var result = await plans.TriggerRecurringPlansAsync();
                    if (!result.Success) throw new InvalidOperationException(result.Error ?? "Processing failed.");
                }
                finally
                {
                    // The server commits each schedule separately, even on partial failure.
                    cache.Invalidate(DataCacheType.All);
                }
            }
            await dialogs.ShowMessageAsync("Schedules processed", "Check History for the posted transactions.");
        }
        catch (Exception ex)
        {
            await dialogs.ShowErrorAsync(ex.Message + " Check History before trying again.");
        }
        finally { _reviewing = false; }
    }
}
