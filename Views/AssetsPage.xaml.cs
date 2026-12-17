using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Dialogs;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Views;

public sealed partial class AssetsPage : Page
{
    public AssetsViewModel ViewModel { get; }

    private readonly Helpers.RowMenu _rowMenu;

    private void RowContextRequested(UIElement sender, Microsoft.UI.Xaml.Input.ContextRequestedEventArgs args) =>
        _rowMenu.Open((FrameworkElement)sender, args);

    private void OpenRowOptions(object sender, RoutedEventArgs args) => _rowMenu.Open((FrameworkElement)sender);

    public AssetsPage()
    {
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
        _rowMenu = new("Account", EditAsset_Click, DeleteAsset_Click);
        InitializeComponent();
        ViewModel = App.GetService<AssetsViewModel>();
        DataContext = ViewModel;
        Loaded += (_, _) => ViewModel.Attach();
        Unloaded += (_, _) => ViewModel.Detach();

        Loaded += AssetsPage_Loaded;
    }

    private async void AssetsPage_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadAssetsAsync();
    }

    private async void AddAsset_Click(object sender, RoutedEventArgs e)
    {
        var dataCache = App.GetService<IDataCacheService>();
        var assetService = App.GetService<IAssetService>();
        var dialogService = App.GetService<IDialogService>();
        var busy = App.GetService<IBusyIndicatorService>();

        List<string> types = dataCache?.CachedAssetTypes ?? (await assetService.GetAssetTypesAsync()).Data ?? new();

        var dialog = new AddAssetDialog(types);

        if (IsLoaded && await dialog.ShowInPaneAsync() && dialog.Result != null)
        {
            using (busy?.BeginBusy("Adding asset account..."))
            {
                var createResp = await assetService.CreateAssetAsync(dialog.Result);
                if (createResp.Success)
                {
                    dataCache?.Invalidate(DataCacheType.Assets | DataCacheType.Analytics);
                    await ViewModel.LoadAssetsAsync();
                }
                else
                {
                    await dialogService.ShowErrorAsync(createResp.Error ?? "Failed to add asset.");
                }
            }
        }
    }

    private async void EditAsset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is Asset asset)
        {
            var dataCache = App.GetService<IDataCacheService>();
            var assetService = App.GetService<IAssetService>();
            var dialogService = App.GetService<IDialogService>();
            var busy = App.GetService<IBusyIndicatorService>();

            List<string> types = dataCache?.CachedAssetTypes ?? (await assetService.GetAssetTypesAsync()).Data ?? new();

            var dialog = new AddAssetDialog(types, asset);

            if (IsLoaded && await dialog.ShowInPaneAsync() && dialog.Result != null)
            {
                using (busy?.BeginBusy("Updating asset account..."))
                {
                    var updateReq = new UpdateAssetRequest
                    {
                        Name = dialog.Result.Name,
                        Type = dialog.Result.Type,
                        Value = dialog.Result.Value,
                        Quantity = dialog.Result.Quantity,
                        Currency = !string.IsNullOrWhiteSpace(dialog.Result.Currency)
                            ? dialog.Result.Currency.ToUpperInvariant()
                            : (!string.IsNullOrWhiteSpace(asset.Currency) ? asset.Currency.ToUpperInvariant() : "INR")
                    };

                    var updateResp = await assetService.UpdateAssetAsync(asset.Id, updateReq);
                    if (updateResp.Success)
                    {
                        dataCache?.Invalidate(DataCacheType.Assets | DataCacheType.Analytics);
                        await ViewModel.LoadAssetsAsync();
                    }
                    else
                    {
                        await dialogService.ShowErrorAsync(updateResp.Error ?? "Failed to update asset.");
                    }
                }
            }
        }
    }

    private async void DeleteAsset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is Asset asset)
        {
            await ViewModel.DeleteAssetCommand.ExecuteAsync(asset);
        }
    }

    private void TransferFunds_Click(object sender, RoutedEventArgs e) => ShellPage.Current?.OpenEntry(transfer: true);
}
