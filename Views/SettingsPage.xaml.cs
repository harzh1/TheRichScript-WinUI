using System.Numerics;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI.ViewManagement;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.ViewModels;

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
            ViewModel.LoadCurrentSettings();
        };
        Unloaded += (_, _) =>
        {
            ViewModel.Detach();
            CurrentPasswordBox.Password = string.Empty;
            NewPasswordBox.Password = string.Empty;
            ConfirmPasswordBox.Password = string.Empty;
        };
    }

    private StackPanel[] GetSectionPanels() => [PersonalDetailsPanel, SecurityPanel, DangerPanel];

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

    private async void Avatar_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.PreviewAvatarAsync(this.XamlRoot);
    }

    private async void UploadAvatar_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.UploadAvatarAsync(this.XamlRoot);
    }

    private void CurrentPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        ViewModel.CurrentPassword = CurrentPasswordBox.Password;
    }

    private void NewPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        ViewModel.NewPassword = NewPasswordBox.Password;
    }

    private void ConfirmPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        ViewModel.ConfirmPassword = ConfirmPasswordBox.Password;
    }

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
        await ViewModel.ResetDataAsync(this.XamlRoot);
    }

    private async void DeleteAccount_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.DeleteAccountAsync(this.XamlRoot);
    }
}
