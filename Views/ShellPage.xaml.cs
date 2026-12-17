using System;
using System.Linq;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using TheRichScript_WinUI.Dialogs;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Views;

public sealed partial class ShellPage : Page
{
    public ShellViewModel ViewModel { get; }

    public ShellPage()
    {
        ViewModel = App.GetService<ShellViewModel>();
        InitializeComponent();
        // Windows.System.VirtualKey has no named OEM comma member.
        var settingsKey = new KeyboardAccelerator { Key = (VirtualKey)0xBC, Modifiers = VirtualKeyModifiers.Control };
        settingsKey.Invoked += (_, args) =>
        {
            args.Handled = true;
            if (!Editing && !ViewModel.IsBusy) Navigate("Settings");
        };
        KeyboardAccelerators.Add(settingsKey);
        DataContext = ViewModel;

        var navService = App.GetService<INavigationService>();
        var rootFrame = (App.MainWindowInstance as MainWindow)?.NavigationRootFrame;
        navService.Initialize(ContentFrame, rootFrame ?? ContentFrame);
        var mainWindow = App.MainWindowInstance as MainWindow;
        _loadingDelay.Tick += ShowLoading;
        _connectTimer.Tick += async (_, _) => await CheckConnectAsync();
        Loaded += (_, _) =>
        {
            _connectTimer.Start();
            _ = CheckConnectAsync();
            navService.Navigated += NavService_Navigated;
            if (mainWindow != null) mainWindow.HamburgerToggleRequested += TogglePane;
        };
        Unloaded += (_, _) =>
        {
            _connectTimer.Stop();
            _formResult?.TrySetResult(false);
            _formResult = null;
            ClearValue(PageLoadingProperty);
            SetLoading(false);
            navService.Navigated -= NavService_Navigated;
            if (mainWindow != null) mainWindow.HamburgerToggleRequested -= TogglePane;
        };
    }

    internal static ShellPage? Current =>
        (App.MainWindowInstance as MainWindow)?.NavigationRootFrame.Content as ShellPage;

    // Poll only for small revision IDs. No action previews or financial records on the navigation path.
    private readonly DispatcherTimer _connectTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private bool _checkingConnect;
    private Models.ConnectChanges? _lastChanges;

    internal async Task CheckConnectAsync(bool settingsRefreshed = false)
    {
        if (_checkingConnect || !IsLoaded) return;
        _checkingConnect = true;
        try
        {
            var response = await App.GetService<IApiService>().GetAsync<Models.ConnectChanges>("connect/changes");
            if (!IsLoaded) return;
            if (response.StatusCode == 404) _connectTimer.Stop();
            if (!response.Success || response.Data is not { } changes || changes == _lastChanges) return;
            var previous = _lastChanges;
            SettingsItem.InfoBadge = changes.Pending > 0 ? new InfoBadge { Value = changes.Pending } : null;
            if (previous != null && previous.PostedRevision != changes.PostedRevision)
                App.GetService<IDataCacheService>().Invalidate(DataCacheType.All);
            if (!settingsRefreshed && ContentFrame.Content is SettingsPage settings) await settings.RefreshConnectedAppsAsync();
            _lastChanges = changes;
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Connect refresh skipped ({ex.GetType().Name})"); }
        finally { _checkingConnect = false; }
    }

    private Control? _returnFocus;
    private FocusState _returnState;
    private bool _closingEntry;
    internal bool Editing => EntryHost.Content is EntryPage;

    internal void OpenEntry(bool transfer = false, Models.Transaction? existing = null)
    {
        if (!CanOpenEntry) return;
        ShowEntry(new EntryPage(transfer, existing));
    }

    private bool CanOpenEntry => IsLoaded && !Editing && !ViewModel.IsBusy;
    private TaskCompletionSource<bool>? _formResult;

    internal Task<bool> ShowFormAsync<T>(T form) where T : UserControl, IEntryForm
    {
        if (!CanOpenEntry) return Task.FromResult(false);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _formResult = result;
        ShowEntry(new EntryPage(form));
        return result.Task;
    }

    private void ShowEntry(EntryPage page)
    {
        _returnFocus = Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(XamlRoot) as Control;
        _returnState = _returnFocus?.FocusState == FocusState.Keyboard ? FocusState.Keyboard : FocusState.Programmatic;

        page.Finished += CloseEntry;
        EntryHost.Content = page;
        Editor.IsPaneOpen = true;
        (App.MainWindowInstance as MainWindow)?.UpdateBackButtonState(true);
    }

    private void EditorSizeChanged(object sender, SizeChangedEventArgs args) =>
        Editor.OpenPaneLength = Math.Min(480, args.NewSize.Width);

    private void EditorClosing(SplitView sender, SplitViewPaneClosingEventArgs args)
    {
        // Native light dismiss cancels a draft. A pending write must finish first.
        if (EntryHost.Content is not EntryPage page) return;
        args.Cancel = page.Saving;
        if (!args.Cancel)
        {
            _closingEntry = true;
            page.IsEnabled = false;
        }
    }

    internal void CloseEntry()
    {
        if (_closingEntry || EntryHost.Content is not EntryPage page || page.Saving) return;
        _closingEntry = true;
        page.IsEnabled = false;
        Editor.IsPaneOpen = false;
    }

    private void EditorClosed(SplitView sender, object args)
    {
        var page = EntryHost.Content as EntryPage;
        if (page != null) page.Finished -= CloseEntry;
        var result = _formResult;
        _formResult = null;
        EntryHost.Content = null;
        _closingEntry = false;
        if (_returnFocus?.IsLoaded == true) _returnFocus.Focus(_returnState);
        _returnFocus = null;
        result?.TrySetResult(page?.Accepted == true);
        (App.MainWindowInstance as MainWindow)?.UpdateBackButtonState(App.GetService<INavigationService>().CanGoBack);
    }

    private void TogglePane()
    {
        if (!Editing) NavView.IsPaneOpen = !NavView.IsPaneOpen;
    }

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
    private readonly DispatcherTimer _loadingDelay = new() { Interval = TimeSpan.FromMilliseconds(160) };
    private static readonly DependencyProperty PageLoadingProperty = DependencyProperty.Register(
        "PageLoading", typeof(bool), typeof(ShellPage),
        new PropertyMetadata(false, (sender, args) => ((ShellPage)sender).SetLoading((bool)args.NewValue)));

    public bool PageLoading
    {
        get => (bool)GetValue(PageLoadingProperty);
        set => SetValue(PageLoadingProperty, value);
    }

    private void SetLoading(bool loading)
    {
        _loadingDelay.Stop();
        if (loading) _loadingDelay.Start();
        else
        {
            PageProgress.Visibility = Visibility.Collapsed;
            PageProgress.IsIndeterminate = false;
        }
    }

    private void ShowLoading(object? sender, object args)
    {
        _loadingDelay.Stop();
        if (!PageLoading || !IsLoaded) return;
        PageProgress.Visibility = Visibility.Visible;
        PageProgress.IsIndeterminate = true;
    }

    private static readonly Dictionary<string, string> Destinations = new()
    {
        ["Dashboard"] = "Dashboard", ["Transactions"] = "Transactions", ["Accounts"] = "Assets",
        ["Analytics"] = "Analytics", ["Budgets"] = "Budgets", ["Categories"] = "Categories",
        ["Goals"] = "Goals", ["Debts & Loans"] = "Debts", ["Settings"] = "Settings",
        ["Scheduled transactions"] = "BudgetsPlans", ["Income sources"] = "IncomeSources",
        ["Templates"] = "Templates", ["New transaction"] = "New", ["Transfer funds"] = "Transfer"
    };

    private void NewEntryKey(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        OpenEntry();
    }

    private void SearchKey(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (Editing || ViewModel.IsBusy) return;
        NavView.IsPaneOpen = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            PageSearch.Focus(FocusState.Keyboard);
            PageSearch.ItemsSource = Destinations.Keys.ToArray();
            PageSearch.IsSuggestionListOpen = true;
        });
    }

    private void SearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            sender.ItemsSource = Destinations.Keys.Where(label =>
                label.Contains(sender.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToArray();
    }

    private void SearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (Editing || ViewModel.IsBusy) return;
        var query = args.QueryText.Trim();
        var label = args.ChosenSuggestion as string ?? Destinations.Keys.FirstOrDefault(name =>
            query.Length > 0 && name.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        if (label == null || !Destinations.TryGetValue(label, out var key)) return;
        sender.Text = "";
        sender.IsSuggestionListOpen = false;
        if (NavView.DisplayMode != NavigationViewDisplayMode.Expanded) NavView.IsPaneOpen = false;
        if (key == "New" || key == "Transfer") OpenEntry(transfer: key == "Transfer");
        else Navigate(key);
    }

    private void RefreshKey(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender,
        Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        RefreshCurrentPage();
    }

    private void RefreshPage(object sender, RoutedEventArgs args) => RefreshCurrentPage();

    private async void RefreshCurrentPage()
    {
        if (Editing || _refreshing || ViewModel.IsBusy || ContentFrame.Content is SettingsPage) return;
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
        if (Editing || _syncingSelection || tag is not string key || !Routes.TryGetValue(key, out var page)) return;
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

    private void SurfaceSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width == e.PreviousSize.Width) return;
        if ((e.NewSize.Width < 600) != (e.PreviousSize.Width < 600) || e.PreviousSize.Width == 0)
            ApplyPageInsets();
        if ((e.NewSize.Width < 430) != (e.PreviousSize.Width < 430) || e.PreviousSize.Width == 0)
            UpdateTransactionSelector();
    }

    private void ApplyPageInsets()
    {
        // Match all three edges to the actual viewport, including after a pane toggle.
        double inset = PageSurface.ActualWidth < 600 ? 16 : 24;
        WorkspaceHeading.Margin = new Thickness(inset, 14, inset, 0);
        CompactTransactions.Margin = new Thickness(inset, 12, inset, 0);
        // Native SelectorBarItem includes eight pixels before the label.
        TransactionTabs.Margin = BudgetTabs.Margin = new Thickness(inset - 8, 8, inset - 8, 0);
        if (ContentFrame.Content is Page { Content: ScrollViewer scroll })
            scroll.Padding = new Thickness(inset, 16, inset, 24);
    }

    private void UpdateTransactionSelector()
    {
        var active = _currentSection == "Transactions";
        var compact = active && PageSurface.ActualWidth is > 0 and < 430;
        TransactionTabs.Visibility = active && !compact ? Visibility.Visible : Visibility.Collapsed;
        CompactTransactions.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        if (!compact) return;
        CompactTransactions.ItemsSource ??= TransactionTabs.Items.Select(item => item.Text).ToArray();
        CompactTransactions.SelectedIndex = TransactionTabs.Items.IndexOf(TransactionTabs.SelectedItem);
    }

    private void CompactTransactionChanged(object sender, SelectionChangedEventArgs e)
    {
        var index = CompactTransactions.SelectedIndex;
        if (index >= 0 && CompactTransactions.Visibility == Visibility.Visible)
            Navigate(TransactionTabs.Items[index].Tag);
    }

    private static bool SyncTabs(SelectorBar bar, string route)
    {
        var tab = bar.Items.FirstOrDefault(item => item.Tag as string == route);
        bar.Visibility = tab == null ? Visibility.Collapsed : Visibility.Visible;
        if (tab != null) bar.SelectedItem = tab;
        return tab != null;
    }

    private readonly Windows.UI.ViewManagement.UISettings _preferences = new();
    private CompositionAnimationGroup? _pageEntrance;
    private ScalarKeyFrameAnimation? _tabFade;
    private string? _currentSection;

    private void AnimatePage(bool changedTab)
    {
        if (!_preferences.AnimationsEnabled) return;
        if (changedTab)
        {
            // A quick tab click can arrive before the section has finished entering.
            if (_pageEntrance != null)
            {
                PageSurface.StopAnimation(_pageEntrance);
                HeaderActions.StopAnimation(_pageEntrance);
            }
            if (_tabFade == null)
            {
                var compositor = ElementCompositionPreview.GetElementVisual(ContentFrame).Compositor;
                _tabFade = compositor.CreateScalarKeyFrameAnimation();
                _tabFade.Target = nameof(Opacity);
                _tabFade.StopBehavior = AnimationStopBehavior.SetToFinalValue;
                _tabFade.Duration = TimeSpan.FromMilliseconds(100);
                _tabFade.InsertKeyFrame(0, 0.65f);
                _tabFade.InsertKeyFrame(1, 1);
            }
            ContentFrame.StartAnimation(_tabFade);
            return;
        }

        if (_tabFade != null) ContentFrame.StopAnimation(_tabFade);
        if (_pageEntrance == null)
        {
            // The shell title stays fixed while actions, tabs and content enter together.
            var compositor = ElementCompositionPreview.GetElementVisual(PageSurface).Compositor;
            var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));
            var slide = compositor.CreateVector3KeyFrameAnimation();
            slide.Target = nameof(Translation);
            slide.StopBehavior = AnimationStopBehavior.SetToFinalValue;
            slide.Duration = TimeSpan.FromMilliseconds(210);
            slide.InsertKeyFrame(0, new Vector3(0, 24, 0));
            slide.InsertKeyFrame(1, Vector3.Zero, ease);
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.Target = nameof(Opacity);
            fade.StopBehavior = AnimationStopBehavior.SetToFinalValue;
            fade.Duration = TimeSpan.FromMilliseconds(145);
            fade.InsertKeyFrame(0, 0.25f);
            fade.InsertKeyFrame(1, 1, ease);
            _pageEntrance = compositor.CreateAnimationGroup();
            _pageEntrance.Add(slide);
            _pageEntrance.Add(fade);
        }
        PageSurface.StartAnimation(_pageEntrance);
        if (HeaderActions.Content != null) HeaderActions.StartAnimation(_pageEntrance);
    }

    private void NavService_Navigated(Type? pageType)
    {
        var route = Routes.FirstOrDefault(pair => pair.Value == pageType).Key;
        if (route == null) return;
        bool changedTab;
        _syncingSelection = true;
        try
        {
            if (ContentFrame.Content is not Page page) return;
            PageTitle.Text = WorkspaceHeader.GetTitle(page);
            HeaderActions.Content = WorkspaceHeader.GetActions(page);
            HeaderBadge.Content = WorkspaceHeader.GetBadge(page);
            RefreshMenu.IsEnabled = pageType != typeof(SettingsPage);
            ClearValue(PageLoadingProperty);
            if (RefreshMenu.IsEnabled)
            {
                SetBinding(PageLoadingProperty, new Microsoft.UI.Xaml.Data.Binding
                {
                    Source = page.DataContext, Path = new PropertyPath("IsLoading"),
                    Mode = Microsoft.UI.Xaml.Data.BindingMode.OneWay
                });
            }
            var transactions = SyncTabs(TransactionTabs, route);
            var budgets = SyncTabs(BudgetTabs, route);
            var parent = transactions ? "Transactions" : budgets ? "Budgets" : route;
            // Compare destinations so keyboard search and Back behave like a direct tab click.
            changedTab = (transactions || budgets) && parent == _currentSection;
            _currentSection = parent;
            ApplyPageInsets();
            UpdateTransactionSelector();
            var item = NavView.MenuItems.Concat(NavView.FooterMenuItems).OfType<NavigationViewItem>()
                .FirstOrDefault(i => i.Tag as string == parent);
            if (item != null && !ReferenceEquals(item, NavView.SelectedItem))
                NavView.SelectedItem = item;
        }
        finally { _syncingSelection = false; }
        AnimatePage(changedTab);
    }
}
