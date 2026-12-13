using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Views;

public sealed partial class ShellPage : Page
{
    public ShellViewModel ViewModel { get; }

    public ShellPage()
    {
        InitializeComponent();
        ViewModel = App.GetService<ShellViewModel>();
        DataContext = ViewModel;

        var navService = App.GetService<INavigationService>();
        var rootFrame = (App.MainWindowInstance as MainWindow)?.NavigationRootFrame;
        navService.Initialize(ContentFrame, rootFrame ?? ContentFrame);
        var mainWindow = App.MainWindowInstance as MainWindow;
        Loaded += (_, _) =>
        {
            navService.Navigated += NavService_Navigated;
            if (mainWindow != null) mainWindow.HamburgerToggleRequested += TogglePane;
        };
        Unloaded += (_, _) =>
        {
            navService.Navigated -= NavService_Navigated;
            if (mainWindow != null) mainWindow.HamburgerToggleRequested -= TogglePane;
        };
    }

    private void TogglePane() => NavView.IsPaneOpen = !NavView.IsPaneOpen;

    private void NavView_Loaded(object sender, RoutedEventArgs e)
    {
        // Sync hamburger visibility on initial load
        UpdateHamburgerVisibility(NavView.DisplayMode);

        // Navigate to dashboard by default
        if (NavView.MenuItems.Count > 0 && NavView.SelectedItem == null)
        {
            NavView.SelectedItem = NavView.MenuItems[0];
        }
    }

    private void NavView_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
    {
        UpdateHamburgerVisibility(args.DisplayMode);
    }

    private void UpdateHamburgerVisibility(NavigationViewDisplayMode displayMode)
    {
        // Show the title bar hamburger button only when NOT in Expanded mode
        if (App.MainWindowInstance is MainWindow mainWindow)
        {
            mainWindow.SetHamburgerVisible(displayMode != NavigationViewDisplayMode.Expanded);
        }
    }

    // Tab destinations are ordinary Frame entries. Only the selected view is created.
    private static readonly Dictionary<string, Type> Routes = new()
    {
        ["Dashboard"] = typeof(DashboardPage),
        ["Transactions"] = typeof(TransactionsPage),
        ["IncomeSources"] = typeof(IncomeSourcesPage),
        ["BudgetsPlans"] = typeof(BudgetsPlansPage),
        ["Templates"] = typeof(TemplatesPage),
        ["Assets"] = typeof(AssetsPage),
        ["Analytics"] = typeof(AnalyticsPage),
        ["Budgets"] = typeof(BudgetsPage),
        ["Categories"] = typeof(CategoriesPage),
        ["Goals"] = typeof(GoalsPage),
        ["Debts"] = typeof(DebtsPage),
        ["Settings"] = typeof(SettingsPage)
    };

    private bool _syncingSelection;
    private bool _refreshing;

    private void RefreshKey(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender,
        Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        RefreshCurrentPage();
    }

    private void RefreshPage(object sender, RoutedEventArgs args) => RefreshCurrentPage();

    private async void RefreshCurrentPage()
    {
        if (_refreshing || ViewModel.IsBusy || ContentFrame.Content is SettingsPage) return;
        _refreshing = true;
        try
        {
            var cache = App.GetService<IDataCacheService>();
            var scope = ContentFrame.Content switch
            {
                AssetsPage => DataCacheType.Assets | DataCacheType.AssetTypes,
                GoalsPage => DataCacheType.Goals,
                DebtsPage => DataCacheType.Debts,
                IncomeSourcesPage => DataCacheType.IncomeSources | DataCacheType.Assets,
                CategoriesPage or BudgetsPage => DataCacheType.Categories | DataCacheType.Analytics,
                BudgetsPlansPage or TemplatesPage => DataCacheType.Plans | DataCacheType.Assets,
                _ => DataCacheType.None
            };
            if (scope != DataCacheType.None) await cache.RevalidateAsync(scope, force: true);
            else if (ContentFrame.Content is DashboardPage dashboard) await dashboard.ViewModel.RefreshAsync();
            else if (ContentFrame.Content is TransactionsPage history) await history.ViewModel.LoadTransactionsAsync();
            else if (ContentFrame.Content is AnalyticsPage analytics) await analytics.ViewModel.RefreshAsync();
        }
        catch (Exception ex) { await App.GetService<IDialogService>().ShowErrorAsync(ex.Message); }
        finally { _refreshing = false; }
    }

    private void Navigate(object? tag)
    {
        if (_syncingSelection || tag is not string key || !Routes.TryGetValue(key, out var page)) return;
        var nav = App.GetService<INavigationService>();
        if (nav.CurrentPageType != page) nav.NavigateTo(page);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args) =>
        Navigate((args.SelectedItemContainer as NavigationViewItem)?.Tag);

    private void TabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.Visibility == Visibility.Visible && sender.IsLoaded)
            Navigate(sender.SelectedItem?.Tag);
    }

    private static bool SyncTabs(SelectorBar bar, string route)
    {
        var tab = bar.Items.FirstOrDefault(item => item.Tag as string == route);
        bar.Visibility = tab == null ? Visibility.Collapsed : Visibility.Visible;
        if (tab != null) bar.SelectedItem = tab;
        return tab != null;
    }

    private void NavService_Navigated(Type? pageType)
    {
        var route = Routes.FirstOrDefault(pair => pair.Value == pageType).Key;
        if (route == null) return;
        _syncingSelection = true;
        try
        {
            RefreshMenu.IsEnabled = pageType != typeof(SettingsPage);
            var transactions = SyncTabs(TransactionTabs, route);
            var budgets = SyncTabs(BudgetTabs, route);
            var parent = transactions ? "Transactions" : budgets ? "Budgets" : route;
            var item = NavView.MenuItems.Concat(NavView.FooterMenuItems).OfType<NavigationViewItem>()
                .FirstOrDefault(i => i.Tag as string == parent);
            if (item != null && !ReferenceEquals(item, NavView.SelectedItem))
                NavView.SelectedItem = item;
        }
        finally { _syncingSelection = false; }
    }
}
