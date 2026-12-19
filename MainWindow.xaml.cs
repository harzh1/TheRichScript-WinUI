using System;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Services;
using Windows.UI;

namespace TheRichScript_WinUI;

public sealed partial class MainWindow : Window
{
    /// <summary>
    /// Raised when the hamburger button in the title bar is clicked.
    /// ShellPage subscribes to this to toggle NavigationView.IsPaneOpen.
    /// </summary>
    public event Action? HamburgerToggleRequested;

    public Frame NavigationRootFrame => RootFrame;
    internal AutoSuggestBox WorkspaceSearch => PageSearch;

    public MainWindow()
    {
        InitializeComponent();

        Controls.PillSearch.Apply(PageSearch);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        Helpers.WindowPlacement.Track(this);
        RootGrid.ActualThemeChanged += (root, _) => UpdateTitleBarTheme(root.ActualTheme);

        try
        {
            AppWindow.SetIcon("Assets/AppIcon.ico");
        }
        catch { }

        var navService = App.GetService<INavigationService>();
        navService.Initialize(RootFrame, RootFrame);
        RootFrame.Navigated += (_, _) =>
        {
            UpdateWorkspaceChrome();
            Starting.IsActive = false;
            Startup.Visibility = Visibility.Collapsed;
        };
        RootGrid.SizeChanged += (_, args) =>
        {
            UpdateSearchWidth(args.NewSize.Width);
            var labels = args.NewSize.Width >= 690 ? Visibility.Visible : Visibility.Collapsed;
            if (LockLabel.Visibility != labels) LockLabel.Visibility = SignOutLabel.Visibility = labels;
        };
        navService.CanGoBackChanged += UpdateBackButtonState;
        UpdateBackButtonState(navService.CanGoBack);
    }

    public void UpdateBackButtonState(bool canGoBack)
    {
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (AppTitleBar != null)
            {
                AppTitleBar.IsBackButtonEnabled = canGoBack;
            }
        });
    }

    private bool TryGoBack()
    {
        if (App.GetService<IBusyIndicatorService>().IsBusy) return true;
        if (RootFrame.Content is Views.ShellPage { Editing: true } shell)
        {
            shell.CloseEntry();
            return true;
        }
        return App.GetService<INavigationService>().GoBack();
    }

    private void AppTitleBar_BackRequested(TitleBar sender, object args) => TryGoBack();

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args)
    {
        HamburgerToggleRequested?.Invoke();
    }

    private void RootGrid_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if ((e.Key == Windows.System.VirtualKey.Left && e.KeyStatus.IsMenuKeyDown) ||
            e.Key == Windows.System.VirtualKey.GoBack)
            e.Handled = TryGoBack();
    }

    private void RootGrid_PointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(RootGrid).Properties.IsXButton1Pressed) e.Handled = TryGoBack();
    }

    public void UpdateTitleBarTheme(ElementTheme theme)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported()) return;

        var titleBar = AppWindow.TitleBar;
        if (titleBar == null) return;

        bool isDark = theme switch
        {
            ElementTheme.Dark => true,
            ElementTheme.Light => false,
            _ => Application.Current.RequestedTheme == ApplicationTheme.Dark
        };

        if (isDark)
        {
            titleBar.ButtonBackgroundColor = Color.FromArgb(0, 0, 0, 0);
            titleBar.ButtonInactiveBackgroundColor = Color.FromArgb(0, 0, 0, 0);
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 240, 240, 240);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 140, 140, 140);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(25, 255, 255, 255);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 255, 255, 255);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(40, 255, 255, 255);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 255, 255, 255);
        }
        else
        {
            titleBar.ButtonBackgroundColor = Color.FromArgb(0, 0, 0, 0);
            titleBar.ButtonInactiveBackgroundColor = Color.FromArgb(0, 0, 0, 0);
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 25, 25, 25);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 130, 130, 130);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(20, 0, 0, 0);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 0, 0, 0);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(35, 0, 0, 0);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 0, 0, 0);
        }
    }

    private void UpdateSearchWidth(double width)
    {
        if (RootFrame.Content is not Views.ShellPage) return;
        // Leave room for both caption button groups and a draggable area.
        AppTitleBar.Subtitle = width < 820 ? string.Empty : "by Santara";
        PageSearch.Width = width < 820 ? Math.Clamp(width - 460, 130, 200) : Math.Min(width - 620, 516);
    }

    internal void UpdateWorkspaceChrome()
    {
        var admin = RootFrame.Content as Views.AdminPage;
        bool unlocked = admin?.IsUnlocked == true;
        bool userWorkspace = RootFrame.Content is Views.ShellPage;
        SearchHost.Visibility = userWorkspace ? Visibility.Visible : Visibility.Collapsed;
        if (userWorkspace) UpdateSearchWidth(RootGrid.ActualWidth);
        if (!userWorkspace)
        {
            PageSearch.IsSuggestionListOpen = false;
            PageSearch.Text = string.Empty;
            PageSearch.ItemsSource = null;
        }
        AppTitleBar.Subtitle = admin == null ? "by Santara" : "Admin Center";
        AdminActions.Visibility = admin == null ? Visibility.Collapsed : Visibility.Visible;
        AdminLock.Visibility = unlocked ? Visibility.Visible : Visibility.Collapsed;
        SetHamburgerVisible(unlocked || userWorkspace);
    }

    private void LockAdmin(object sender, RoutedEventArgs e) => (RootFrame.Content as Views.AdminPage)?.Lock();
    private void SignOutAdmin(object sender, RoutedEventArgs e) => (RootFrame.Content as Views.AdminPage)?.SignOut();

    public void SetHamburgerVisible(bool visible)
    {
        if (AppTitleBar != null)
        {
            AppTitleBar.IsPaneToggleButtonVisible = visible;
        }
    }
}
