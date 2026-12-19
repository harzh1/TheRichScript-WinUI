using System;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace TheRichScript_WinUI.Services;

public interface INavigationService
{
    void Initialize(Frame shellFrame, Frame rootFrame);
    bool NavigateTo(Type pageType, object? parameter = null, NavigationTransitionInfo? transitionInfo = null);
    bool NavigateRoot(Type pageType, object? parameter = null);
    bool OpenWorkspace(IAuthService auth) => NavigateRoot(auth.CurrentUser?.Role switch
    {
        "ADMIN" when auth.IsAuthenticated => typeof(Views.AdminPage),
        "USER" when auth.IsAuthenticated => typeof(Views.ShellPage),
        _ => typeof(Views.LoginPage)
    });
    bool GoBack();
    bool CanGoBack { get; }
    Type? CurrentPageType { get; }
    event Action<Type?>? Navigated;
    event Action<bool>? CanGoBackChanged;
}

public class NavigationService : INavigationService
{
    private readonly Windows.UI.ViewManagement.UISettings _preferences = new();
    private NavigationTransitionInfo Transition() => _preferences.AnimationsEnabled
        ? new EntranceNavigationTransitionInfo() : new SuppressNavigationTransitionInfo();

    private Frame? _shellFrame;
    private Frame? _rootFrame;

    public Type? CurrentPageType => _shellFrame?.CurrentSourcePageType ?? _rootFrame?.CurrentSourcePageType;
    public bool CanGoBack => (_shellFrame != null && _shellFrame.CanGoBack) || (_rootFrame != null && _rootFrame.CanGoBack);

    public event Action<Type?>? Navigated;
    public event Action<bool>? CanGoBackChanged;

    public void Initialize(Frame shellFrame, Frame rootFrame)
    {
        if (_shellFrame != null)
        {
            _shellFrame.Navigated -= OnFrameNavigated;
        }
        if (_rootFrame != null && _rootFrame != _shellFrame)
        {
            _rootFrame.Navigated -= OnFrameNavigated;
        }

        _shellFrame = shellFrame;
        _rootFrame = rootFrame;

        if (_shellFrame != null)
        {
            _shellFrame.Navigated += OnFrameNavigated;
        }
        if (_rootFrame != null && _rootFrame != _shellFrame)
        {
            _rootFrame.Navigated += OnFrameNavigated;
        }

        CanGoBackChanged?.Invoke(CanGoBack);
    }

    private void OnFrameNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        Navigated?.Invoke(e.SourcePageType);
        CanGoBackChanged?.Invoke(CanGoBack);
    }

    public bool NavigateTo(Type pageType, object? parameter = null, NavigationTransitionInfo? transitionInfo = null)
    {
        if (_shellFrame == null) return false;
        if (_shellFrame.CurrentSourcePageType == pageType && parameter == null) return false;
        // The shell chooses between a section entrance and a content-only tab fade.
        transitionInfo ??= _shellFrame == _rootFrame ? Transition() : new SuppressNavigationTransitionInfo();
        return _shellFrame.Navigate(pageType, parameter, transitionInfo);
    }

    public bool NavigateRoot(Type pageType, object? parameter = null)
    {
        if (_rootFrame == null) return false;
        var rootFrame = _rootFrame;
        if (_shellFrame != rootFrame) Initialize(rootFrame, rootFrame);
        var result = rootFrame.Navigate(pageType, parameter, Transition());
        rootFrame.BackStack.Clear();
        CanGoBackChanged?.Invoke(CanGoBack);
        return result;
    }

    public bool GoBack()
    {
        if (_shellFrame != null && _shellFrame.CanGoBack)
        {
            if (_shellFrame == _rootFrame && _preferences.AnimationsEnabled) _shellFrame.GoBack();
            else _shellFrame.GoBack(new SuppressNavigationTransitionInfo());
            return true;
        }
        if (_rootFrame != null && _rootFrame.CanGoBack)
        {
            if (_preferences.AnimationsEnabled) _rootFrame.GoBack();
            else _rootFrame.GoBack(new SuppressNavigationTransitionInfo());
            return true;
        }
        return false;
    }
}
