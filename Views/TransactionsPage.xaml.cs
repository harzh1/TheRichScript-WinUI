using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using TheRichScript_WinUI.Dialogs;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Views;

public sealed partial class TransactionsPage : Page
{
    public TransactionsViewModel ViewModel { get; }

    private readonly Helpers.RowMenu _rowMenu;

    private void RowContextRequested(UIElement sender, Microsoft.UI.Xaml.Input.ContextRequestedEventArgs args) =>
        _rowMenu.Open((FrameworkElement)sender, args);

    private void OpenRowOptions(object sender, RoutedEventArgs args) => _rowMenu.Open((FrameworkElement)sender);

    public TransactionsPage()
    {
        ViewModel = App.GetService<TransactionsViewModel>();
        DataContext = ViewModel;
        Loaded += (_, _) => ViewModel.Attach();
        Unloaded += (_, _) => ViewModel.Detach();
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
        _rowMenu = new("Transaction", EditTx_Click, DeleteTx_Click);
        InitializeComponent();

        Loaded += TransactionsPage_Loaded;
    }

    private async void TransactionsPage_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadTransactionsAsync();
    }

    private async void MainScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        if (sender is ScrollViewer sv)
        {
            // When within 250px of the bottom, fetch the next page automatically
            if (sv.VerticalOffset >= sv.ScrollableHeight - 250 && sv.ScrollableHeight > 0)
            {
                if (ViewModel.HasMoreTransactions && !ViewModel.IsLoading && !ViewModel.IsLoadingMore)
                {
                    await ViewModel.LoadMoreTransactionsAsync();
                }
            }
        }
    }

    private void AddTransaction_Click(object sender, RoutedEventArgs e) => ShellPage.Current?.OpenEntry();

    private void EditTx_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Transaction tx }) ShellPage.Current?.OpenEntry(existing: tx);
    }

    private async void DeleteTx_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is Transaction tx)
        {
            await ViewModel.DeleteTransactionCommand.ExecuteAsync(tx);
        }
    }

    private async void ViewReceipt_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string imgUrl && !string.IsNullOrWhiteSpace(imgUrl))
        {
            var image = new Image
            {
                Source = new BitmapImage(new Uri(imgUrl)),
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                MaxWidth = 700,
                MaxHeight = 600
            };

            var dialog = new ContentDialog
            {
                Title = "Receipt Preview",
                Content = image,
                CloseButtonText = "Close",
                XamlRoot = this.XamlRoot,
                RequestedTheme = (App.MainWindowInstance?.Content as FrameworkElement)?.RequestedTheme ?? ElementTheme.Default
            };

            await dialog.ShowAsync();
        }
    }
}
