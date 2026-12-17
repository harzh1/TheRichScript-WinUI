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

    private void QuickAddTransaction_Click(object sender, RoutedEventArgs e) => ShellPage.Current?.OpenEntry();

    private void QuickTransfer_Click(object sender, RoutedEventArgs e) => ShellPage.Current?.OpenEntry(transfer: true);

    private async void QuickAdd_Click(object sender, RoutedEventArgs e)
    {
        var form = new QuickAddForm(ViewModel);
        if (await form.ShowInPaneAsync() && form.Entry != null)
            await ViewModel.LogQuickAddTransactionAsync(form.Entry);
        else if (form.OpenTemplates && IsLoaded)
            App.GetService<INavigationService>().NavigateTo(typeof(TemplatesPage));
    }
}
