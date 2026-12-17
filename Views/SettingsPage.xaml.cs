using System.Numerics;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI.ViewManagement;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using TheRichScript_WinUI.ViewModels;
using TheRichScript_WinUI.Dialogs;

namespace TheRichScript_WinUI.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; }

    public SettingsPage()
    {
        ViewModel = App.GetService<SettingsViewModel>();
        DataContext = ViewModel;
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
        InitializeComponent();

        Loaded += (_, _) =>
        {
            ConfigureSectionMotion();
            ViewModel.Attach();
            _ = RefreshConnectedAppsAsync();
            ViewModel.LoadCurrentSettings();
            _ = ViewModel.WaitForCatalogAsync();
        };
        Unloaded += (_, _) =>
        {
            ClearConnectedApps();
            ViewModel.Detach();
        };
    }

    private StackPanel[] GetSectionPanels() => [DangerPanel, ConnectPanel];

    private bool _motionEnabled;

    private void ConfigureSectionMotion()
    {
        var enabled = new UISettings().AnimationsEnabled;
        if (_motionEnabled == enabled) return;
        _motionEnabled = enabled;
        if (!enabled)
        {
            foreach (var panel in GetSectionPanels())
            {
                ElementCompositionPreview.SetImplicitShowAnimation(panel, null);
                ElementCompositionPreview.SetImplicitHideAnimation(panel, null);
            }
            return;
        }

        var compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        var easeOut = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        var openDuration = TimeSpan.FromMilliseconds(180);
        var closeDuration = TimeSpan.FromMilliseconds(110);

        var slideIn = compositor.CreateVector3KeyFrameAnimation();
        slideIn.Target = "Translation";
        slideIn.Duration = openDuration;
        slideIn.InsertKeyFrame(0f, new Vector3(0f, -6f, 0f));
        slideIn.InsertKeyFrame(1f, Vector3.Zero, easeOut);

        var fadeIn = compositor.CreateScalarKeyFrameAnimation();
        fadeIn.Target = "Opacity";
        fadeIn.Duration = openDuration;
        fadeIn.InsertKeyFrame(0f, 0f);
        fadeIn.InsertKeyFrame(1f, 1f, easeOut);

        var reveal = compositor.CreateAnimationGroup();
        reveal.Add(slideIn);
        reveal.Add(fadeIn);

        var fadeOut = compositor.CreateScalarKeyFrameAnimation();
        fadeOut.Target = "Opacity";
        fadeOut.Duration = closeDuration;
        fadeOut.InsertExpressionKeyFrame(0f, "this.StartingValue");
        fadeOut.InsertKeyFrame(1f, 0f);

        // Animate visuals after layout and leave sizing to XAML.
        foreach (var panel in GetSectionPanels())
        {
            ElementCompositionPreview.SetIsTranslationEnabled(panel, true);
            ElementCompositionPreview.SetImplicitShowAnimation(panel, reveal);
            ElementCompositionPreview.SetImplicitHideAnimation(panel, fadeOut);
        }
    }

    private async void PhotoOptions_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.HasAvatar)
            FlyoutBase.ShowAttachedFlyout((FrameworkElement)sender);
        else
            await ViewModel.UploadAvatarAsync();
    }

    private async void PersonalDetails_Click(object sender, RoutedEventArgs e) =>
        await new ProfileForm(ViewModel).ShowInPaneAsync();

    private async void Security_Click(object sender, RoutedEventArgs e) =>
        await new PasswordForm(ViewModel).ShowInPaneAsync();

    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox cb && cb.SelectedItem is string theme && !string.IsNullOrEmpty(theme))
        {
            ViewModel.SelectedTheme = theme;
            ViewModel.SaveThemePreference();
        }
    }

    private async void ResetData_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.ResetDataAsync();
    }

    private async void DeleteAccount_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.DeleteAccountAsync();
    }
}
