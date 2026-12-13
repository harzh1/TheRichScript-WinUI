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

public sealed partial class DashboardPage : Page
{
    private bool _isDialogOpen;
    public DashboardViewModel ViewModel { get; }

    public DashboardPage()
    {
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
        InitializeComponent();
        ViewModel = App.GetService<DashboardViewModel>();
        DataContext = ViewModel;
        Metrics.Configure(ViewModel);
        Unloaded += (_, _) =>
        {
            ViewModel.PropertyChanged -= OnDataChanged;
            ViewModel.Detach();
        };

        Loaded += DashboardPage_Loaded;
    }

    private async void DashboardPage_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Attach();
        ViewModel.PropertyChanged += OnDataChanged;
        await ViewModel.LoadDashboardDataAsync();
        if (IsLoaded) UpdateSummary();
    }

    private void OnDataChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardViewModel.Analytics)) UpdateSummary();
    }

    private void UpdateSummary()
    {
        Metrics.Show(ViewModel.Analytics);
        Trends.SetData(ViewModel.Analytics);
    }

    private async void QuickAddTransaction_Click(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen) return;
        _isDialogOpen = true;

        try
        {
            var dataCache = App.GetService<IDataCacheService>();
            var txService = App.GetService<ITransactionService>();
            var dialogService = App.GetService<IDialogService>();
            var busy = App.GetService<IBusyIndicatorService>();

            List<Asset> assets = dataCache?.CachedAssets ?? (await App.GetService<IAssetService>().GetAssetsAsync()).Data ?? new();
            List<string> cats = dataCache?.CachedCategories?.Select(c => c.Name).ToList() ?? (await App.GetService<ICategoryService>().GetCategoriesAsync()).Data?.Select(c => c.Name).ToList() ?? new();
            List<IncomeSource> incomeSources = dataCache?.CachedIncomeSources ?? (await App.GetService<IIncomeSourceService>().GetIncomeSourcesAsync()).Data ?? new();

            var dialog = new AddTransactionDialog(assets, cats, incomeSources)
            {
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && dialog.Result != null)
            {
                using (busy?.BeginBusy("Adding transaction..."))
                {
                    var createResp = await txService.CreateTransactionAsync(dialog.Result);
                    if (createResp.Success)
                    {
                        dataCache?.Invalidate(DataCacheType.Transactions | DataCacheType.Assets | DataCacheType.Analytics);
                        await ViewModel.LoadDashboardDataAsync();
                    }
                    else
                    {
                        await dialogService.ShowErrorAsync(createResp.Error ?? "Failed to create transaction.");
                    }
                }
            }
        }
        catch { }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private async void QuickTransfer_Click(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen) return;
        _isDialogOpen = true;

        try
        {
            var dataCache = App.GetService<IDataCacheService>();
            var assetService = App.GetService<IAssetService>();
            var dialogService = App.GetService<IDialogService>();
            var busy = App.GetService<IBusyIndicatorService>();

            List<Asset> assets = dataCache?.CachedAssets ?? (await assetService.GetAssetsAsync()).Data ?? new();

            if (assets.Count < 2)
            {
                await dialogService.ShowErrorAsync("You need at least two assets/accounts to perform a fund transfer.");
                return;
            }

            var dialog = new TransferAssetDialog(assets)
            {
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && dialog.Result != null)
            {
                using (busy?.BeginBusy("Processing fund transfer..."))
                {
                    var transferResp = await assetService.TransferAssetAsync(dialog.Result);
                    if (transferResp.Success)
                    {
                        dataCache?.Invalidate(DataCacheType.Assets | DataCacheType.Transactions | DataCacheType.Analytics);
                        await ViewModel.LoadDashboardDataAsync();
                    }
                    else
                    {
                        await dialogService.ShowErrorAsync(transferResp.Error ?? "Transfer failed.");
                    }
                }
            }
        }
        catch { }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private void QuickFlyout_Opening(object sender, object e)
    {
        QuickAccount.ItemsSource = ViewModel.AvailableAssets;
        TemplatePicker.ItemsSource = ViewModel.QuickAddTemplates;
        TemplatePicker.SelectedIndex = ViewModel.QuickAddTemplates.Count > 0 ? 0 : -1;
        PopulateTemplate();
    }

    private void TemplateChanged(object sender, SelectionChangedEventArgs e) => PopulateTemplate();

    private void PopulateTemplate()
    {
        var template = TemplatePicker.SelectedItem as PlannedExpense;
        LogButton.IsEnabled = template != null;
        QuickHint.Text = template == null ? "Create a template in Transactions to get started." :
            $"{(template.IsIncome ? "Income" : "Expense")} · {template.Category}";
        QuickAmount.Value = template?.Amount ?? double.NaN;
        QuickAccount.SelectedItem = ViewModel.AvailableAssets.FirstOrDefault(a => a.Id == template?.AssetId);
    }

    private void OpenTemplates_Click(object sender, RoutedEventArgs e)
    {
        QuickFlyout.Hide();
        App.GetService<INavigationService>().NavigateTo(typeof(TemplatesPage));
    }

    private async void LogQuickAdd_Click(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen || TemplatePicker.SelectedItem is not PlannedExpense template) return;
        if (!double.IsFinite(QuickAmount.Value) || QuickAmount.Value <= 0 || QuickAccount.SelectedItem is not Asset account)
        {
            QuickHint.Text = "Enter a positive amount and choose an account.";
            return;
        }
        // Overrides are for this entry only. Never edit the cached template.
        var entry = new PlannedExpense
        {
            Name = template.Name, Category = template.Category, TxType = template.TxType,
            Amount = QuickAmount.Value, AssetId = account.Id
        };
        _isDialogOpen = true;
        QuickFlyout.Hide();
        try { await ViewModel.LogQuickAddTransactionAsync(entry); }
        finally { _isDialogOpen = false; }
    }
}
