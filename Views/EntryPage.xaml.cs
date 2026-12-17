using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TheRichScript_WinUI.Controls;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Dialogs;
using TheRichScript_WinUI.Services;
using Windows.System;

namespace TheRichScript_WinUI.Views;

public sealed partial class EntryPage : Page
{
    private readonly Transaction? _existing;
    private readonly bool _transfer;
    private readonly IDataCacheService _cache = App.GetService<IDataCacheService>();
    internal bool Saving { get; private set; }
    internal bool Accepted { get; private set; }
    internal event Action? Finished;

    internal EntryPage(IEntryForm form)
    {
        InitializeComponent();
        Heading.Text = form.Title;
        Save.Content = form.PrimaryButtonText;
        Fields.Content = form;
        Working.IsIndeterminate = false;
        Working.Visibility = Visibility.Collapsed;
        Save.IsEnabled = true;
        Loaded += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (!IsLoaded || !IsEnabled) return;
            var first = FocusManager.FindFirstFocusableElement(Fields) as Control;
            (first ?? Cancel).Focus(FocusState.Programmatic);
        });
    }

    internal EntryPage(bool transfer, Transaction? existing)
    {
        InitializeComponent();
        _existing = existing;
        _transfer = transfer;
        Heading.Text = transfer ? "Transfer funds" : existing == null ? "New transaction" : "Edit transaction";
        Save.Content = transfer ? "Transfer" : existing == null ? "Add transaction" : "Save changes";
        Loaded += LoadFields;
    }

    private async void LoadFields(object sender, RoutedEventArgs args)
    {
        Loaded -= LoadFields;
        try
        {
            var assets = _cache.GetAssetsAsync();
            if (_transfer)
            {
                var accounts = await assets;
                if (!IsLoaded) return;
                if (accounts.Count < 2)
                {
                    ShowError("Add at least two accounts before transferring funds.");
                    return;
                }
                Fields.Content = new TransferForm(accounts);
            }
            else
            {
                var categories = _cache.GetCategoriesAsync();
                var sources = _cache.GetIncomeSourcesAsync();
                await Task.WhenAll(assets, categories, sources, App.CatalogReady);
                if (!IsLoaded) return;
                if (assets.Result.Count == 0)
                {
                    ShowError("Add an account before recording a transaction.");
                    return;
                }
                Fields.Content = new TransactionForm(assets.Result,
                    categories.Result.Select(c => c.Name).ToList(), sources.Result, _existing);
            }
            Save.IsEnabled = true;
            DispatcherQueue.TryEnqueue(() =>
            {
                if (IsLoaded && Fields.Content is FrameworkElement form &&
                    form.FindName(_transfer ? "FromAssetComboBox" : "AmountNumberBox") is Control first)
                    first.Focus(FocusState.Programmatic);
            });
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { Working.IsIndeterminate = false; Working.Visibility = Visibility.Collapsed; }
    }

    private void ShowError(string message)
    {
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    private async void Save_Click(object sender, RoutedEventArgs args)
    {
        if (Saving || !IsEnabled || !Save.IsEnabled) return;
        ErrorBar.IsOpen = false;
        if (Fields.Content is IEntryForm form)
        {
            Saving = true;
            try
            {
                // Allow synchronous validation to focus the invalid field.
                var pending = form.SubmitAsync();
                if (!pending.IsCompleted)
                {
                    Save.IsEnabled = Cancel.IsEnabled = Fields.IsEnabled = false;
                    Working.Visibility = Visibility.Visible;
                    Working.IsIndeterminate = true;
                }
                Accepted = await pending;
            }
            catch (Exception ex) { ShowError(ex.Message); }
            finally
            {
                Saving = false;
                Working.IsIndeterminate = false;
                Working.Visibility = Visibility.Collapsed;
                Save.IsEnabled = Cancel.IsEnabled = Fields.IsEnabled = true;
            }
            if (Accepted && IsLoaded) Finished?.Invoke();
            return;
        }

        Func<Task<ApiResponse<Transaction>>> submit;
        if (Fields.Content is TransferForm transfer && transfer.TrySubmit())
            submit = () => App.GetService<IAssetService>().TransferAssetAsync(transfer.Result!);
        else if (Fields.Content is TransactionForm transaction && transaction.TrySubmit())
        {
            var service = App.GetService<ITransactionService>();
            submit = _existing == null
                ? () => service.CreateTransactionAsync(transaction.Result!)
                : () => service.UpdateTransactionAsync(_existing.Id, transaction.UpdateResult!);
        }
        else return;

        Saving = true;
        Save.IsEnabled = Cancel.IsEnabled = Fields.IsEnabled = false;
        Working.Visibility = Visibility.Visible;
        Working.IsIndeterminate = true;
        try
        {
            var response = await submit();
            if (!IsLoaded) return;
            if (!response.Success)
            {
                ShowError(response.Error ?? "Could not save. Check your details and try again.");
                return;
            }
        }
        catch (Exception ex) { ShowError(ex.Message); return; }
        finally
        {
            Saving = false;
            Working.IsIndeterminate = false;
            Working.Visibility = Visibility.Collapsed;
            Save.IsEnabled = Cancel.IsEnabled = Fields.IsEnabled = true;
        }
        Finished?.Invoke();
        _cache.Invalidate(DataCacheType.Transactions | DataCacheType.Assets | DataCacheType.Analytics |
            (_transfer ? DataCacheType.None : DataCacheType.Categories | DataCacheType.IncomeSources));
    }

    private void Cancel_Click(object sender, RoutedEventArgs args) => Finished?.Invoke();

    private void EntryKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Let an open picker consume Escape first, otherwise intercept it before
        // NumberBox handles it as an edit cancellation.
        if (!e.Handled && e.Key == VirtualKey.Escape && !Saving &&
            !Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot)
                .Any(popup => popup.IsLightDismissEnabled))
        {
            e.Handled = true;
            Finished?.Invoke();
        }
    }
}
