using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using TheRichScript_WinUI.Dialogs;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TheRichScript_WinUI.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogService;
    private readonly INavigationService _navigationService;
    private readonly IBusyIndicatorService _busyIndicatorService;
    private readonly IDataCacheService _dataCacheService;

    [ObservableProperty]
    private string displayName = string.Empty;

    [ObservableProperty]
    private string firstName = string.Empty;

    [ObservableProperty]
    private string lastName = string.Empty;

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string country = "IN";

    [ObservableProperty]
    private string currency = "INR";

    [ObservableProperty]
    private string? avatarUrl;

    [ObservableProperty]
    private ImageSource? profilePictureImage;

    [ObservableProperty]
    private bool hasAvatar;

    [ObservableProperty]
    private string initials = "U";

    public string AppVersion
    {
        get
        {
            try
            {
                var package = Windows.ApplicationModel.Package.Current;
                var v = package.Id.Version;
                return $"v{v.Major}.{v.Minor}.{v.Build}";
            }
            catch
            {
                var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                return v != null ? $"v{v.Major}.{v.Minor}.{v.Build}" : "v0.1.3";
            }
        }
    }

    [ObservableProperty]
    private string selectedTheme = "Default";

    [ObservableProperty]
    private string apiBaseUrl = AppSettings.DefaultProductionApiUrl;

    [ObservableProperty]
    private bool isUploadingAvatar;


    [ObservableProperty]
    private bool isResettingData;

    [ObservableProperty]
    private bool isDeletingAccount;

    [ObservableProperty]
    private bool catalogUnavailable = !CountryCurrencyData.IsReady;

    internal async Task WaitForCatalogAsync()
    {
        if (CatalogUnavailable && await App.CatalogReady && CatalogUnavailable)
            await RetryCatalogAsync();
    }

    [RelayCommand]
    private async Task RetryCatalogAsync()
    {
        CatalogUnavailable = !await CountryCurrencyData.LoadAsync(App.GetService<IApiService>(), _settingsService.Settings);
        OnPropertyChanged(nameof(AllCountries));
        OnPropertyChanged(nameof(AllCurrencies));
        if (CatalogUnavailable)
        {
            await _dialogService.ShowErrorAsync("Unable to load country and currency choices. Check your API connection.");
            return;
        }
        Country = _authService.CurrentUser?.Country ?? Country;
        Currency = _authService.CurrentUser?.Currency ?? Currency;
        OnPropertyChanged(nameof(Country));
        OnPropertyChanged(nameof(Currency));
    }

    public IReadOnlyList<CountryInfo> AllCountries => CountryCurrencyData.AllCountries;
    public IReadOnlyList<CurrencyInfo> AllCurrencies => CountryCurrencyData.AllCurrencies;
    public List<string> AvailableThemes { get; } = new() { "Default", "Light", "Dark" };

    public SettingsViewModel(
        IAuthService authService,
        ISettingsService settingsService,
        IDialogService dialogService,
        INavigationService navigationService,
        IBusyIndicatorService busyIndicatorService,
        IDataCacheService dataCacheService)
    {
        _authService = authService;
        _settingsService = settingsService;
        _dialogService = dialogService;
        _navigationService = navigationService;
        _busyIndicatorService = busyIndicatorService;
        _dataCacheService = dataCacheService;

        LoadCurrentSettings();
    }

    public void Attach() => _authService.UserStateChanged += OnUserStateChanged;
    public void Detach() => _authService.UserStateChanged -= OnUserStateChanged;

    private void OnUserStateChanged(User? user)
    {
        if (user != null) UpdateUserProperties(user);
    }

    public void LoadCurrentSettings()
    {
        var user = _authService.CurrentUser;
        if (user != null)
        {
            UpdateUserProperties(user);
        }

        SelectedTheme = _settingsService.Settings.AppTheme;
        ApiBaseUrl = _settingsService.Settings.ApiBaseUrl;
    }

    private void UpdateUserProperties(User user)
    {
        DisplayName = user.FullName;
        FirstName = user.FirstName;
        LastName = user.LastName ?? string.Empty;
        Email = user.Email;
        Country = user.Country;
        Currency = user.Currency;
        AvatarUrl = user.AvatarUrl;
        Initials = user.Initials;
        HasAvatar = !string.IsNullOrWhiteSpace(user.AvatarUrl);

        if (!string.IsNullOrWhiteSpace(user.AvatarUrl) && Uri.TryCreate(user.AvatarUrl, UriKind.Absolute, out var uri))
        {
            ProfilePictureImage = new BitmapImage(uri);
        }
        else
        {
            ProfilePictureImage = null;
        }
    }

    [RelayCommand]
    public async Task PreviewAvatarAsync()
    {
        var user = _authService.CurrentUser;
        if (user != null && !string.IsNullOrWhiteSpace(user.AvatarUrl))
        {
            var dialog = new AvatarPreviewDialog(user);
            if (await dialog.ShowInPaneAsync())
            {
                await UploadAvatarAsync();
            }
        }
        else
        {
            await UploadAvatarAsync();
        }
    }

    [RelayCommand]
    public async Task UploadAvatarAsync()
    {
        if (IsUploadingAvatar) return;

        try
        {
            var picker = new FileOpenPicker
            {
                ViewMode = PickerViewMode.Thumbnail,
                SuggestedStartLocation = PickerLocationId.PicturesLibrary
            };
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".webp");

            var hwnd = WindowNative.GetWindowHandle(App.MainWindowInstance);
            InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file == null) return;

            // Open 360x360 Crop & Zoom Selector
            var cropDialog = new CropAvatarDialog(file.Path);
            if (!await cropDialog.ShowInPaneAsync() || string.IsNullOrWhiteSpace(cropDialog.CroppedFilePath))
            {
                return;
            }

            IsUploadingAvatar = true;

            var success = await _authService.UploadAvatarAsync(cropDialog.CroppedFilePath);
            if (success)
            {
                if (_authService.CurrentUser != null)
                {
                    UpdateUserProperties(_authService.CurrentUser);
                }
                await _dialogService.ShowMessageAsync("Photo Updated", "Your profile photo has been updated successfully.");
            }
            else
            {
                await _dialogService.ShowErrorAsync("Failed to upload profile photo. Please try again.");
            }
        }
        catch (Exception ex)
        {
            await _dialogService.ShowErrorAsync(ex.Message, "Error uploading photo");
        }
        finally
        {
            IsUploadingAvatar = false;
        }
    }

    [RelayCommand]
    public async Task RemoveAvatarAsync()
    {
        if (IsUploadingAvatar) return;

        var confirmed = await _dialogService.ShowConfirmationAsync(
            "Remove Profile Photo",
            "Are you sure you want to remove your profile photo?",
            "Remove",
            "Cancel");

        if (!confirmed) return;

        IsUploadingAvatar = true;

        try
        {
            var success = await _authService.RemoveAvatarAsync();
            if (success)
            {
                if (_authService.CurrentUser != null)
                {
                    UpdateUserProperties(_authService.CurrentUser);
                }
                await _dialogService.ShowMessageAsync("Photo Removed", "Your profile photo has been removed.");
            }
            else
            {
                await _dialogService.ShowErrorAsync("Failed to remove profile photo.");
            }
        }
        catch (Exception ex)
        {
            await _dialogService.ShowErrorAsync(ex.Message);
        }
        finally
        {
            IsUploadingAvatar = false;
        }
    }

    internal async ValueTask<bool> SaveProfileAsync(string firstName, string lastName, string? country, string? currency)
    {
        if (string.IsNullOrWhiteSpace(firstName))
        {
            await _dialogService.ShowErrorAsync("First name is required.");
            return false;
        }

        if (CountryCurrencyData.FindCountry(country) == null || CountryCurrencyData.FindCurrency(currency) == null)
        {
            await _dialogService.ShowErrorAsync("Load and select a country and currency before saving.");
            return false;
        }

        try
        {
            var req = new UpdateProfileRequest
            {
                FirstName = firstName.Trim(),
                LastName = string.IsNullOrWhiteSpace(lastName) ? null : lastName.Trim(),
                Country = country?.Trim().ToUpperInvariant() ?? "IN",
                Currency = currency?.Trim().ToUpperInvariant() ?? "INR"
            };

            var success = await _authService.UpdateProfileAsync(req);
            if (success)
            {
                await _dialogService.ShowMessageAsync("Success", "Profile updated successfully.");
                return true;
            }
            else
            {
                await _dialogService.ShowErrorAsync("Failed to update profile.");
            }
        }
        catch (Exception ex)
        {
            await _dialogService.ShowErrorAsync(ex.Message);
        }
        return false;
    }

    internal async ValueTask<bool> ChangePasswordAsync(string currentPassword, string newPassword, string confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(currentPassword))
        {
            await _dialogService.ShowErrorAsync("Please enter your current password.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            await _dialogService.ShowErrorAsync("New password must be at least 6 characters.");
            return false;
        }

        if (newPassword != confirmPassword)
        {
            await _dialogService.ShowErrorAsync("New passwords do not match.");
            return false;
        }


        try
        {
            var success = await _authService.UpdatePasswordAsync(currentPassword, newPassword);
            if (success)
            {
                await _dialogService.ShowMessageAsync("Success", "Password changed successfully.");
                return true;
            }
            else
            {
                await _dialogService.ShowErrorAsync("Failed to change password. Please verify your current password.");
            }
        }
        catch (Exception ex)
        {
            await _dialogService.ShowErrorAsync(ex.Message);
        }
        return false;
    }

    [RelayCommand]
    private async Task SaveAppSettingsAsync()
    {
        _settingsService.Settings.AppTheme = SelectedTheme;
        var changedEndpoint = _settingsService.Settings.ApiBaseUrl != ApiBaseUrl;
        _settingsService.Settings.ApiBaseUrl = ApiBaseUrl;
        _settingsService.Settings.PreferredCurrency = Currency;
        _settingsService.SaveSettings();

        if (changedEndpoint) await RetryCatalogAsync();
        await _dialogService.ShowMessageAsync("Settings Saved", "Application settings have been saved.");
    }

    public void SaveThemePreference()
    {
        if (string.IsNullOrEmpty(SelectedTheme) ||
            string.Equals(SelectedTheme, _settingsService.Settings.AppTheme, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _settingsService.Settings.AppTheme = SelectedTheme;
        _settingsService.SaveSettings();
    }

    [RelayCommand]
    private void SetProductionApiUrl()
    {
        ApiBaseUrl = AppSettings.DefaultProductionApiUrl;
    }

    [RelayCommand]
    private void SetLocalApiUrl()
    {
        ApiBaseUrl = AppSettings.LocalApiUrl;
    }

    [RelayCommand]
    public async Task ResetDataAsync()
    {
        if (IsResettingData || IsDeletingAccount) return;

        var dialog = new PasswordConfirmationDialog(
            title: "Reset All Financial Data",
            message: "This will permanently erase all your transactions, assets, debts, budgets, and savings goals. Your account profile, email, and password will remain active. Are you sure?",
            primaryButtonText: "Reset All Data",
            warningTitle: "Irreversible Action Warning",
            warningMessage: "All recorded financial data across your workspace will be wiped permanently.");

        if (!await dialog.ShowInPaneAsync() || string.IsNullOrWhiteSpace(dialog.ConfirmedPassword))
        {
            return;
        }

        IsResettingData = true;
        using (_busyIndicatorService.BeginBusy("Resetting all financial records..."))
        {
            try
            {
                var response = await _authService.ResetAllDataAsync(dialog.ConfirmedPassword);
                if (response.Success)
                {
                    await _dialogService.ShowMessageAsync(
                        "Data Reset Complete",
                        "All transactions, assets, budgets, debts, and goals have been successfully reset.");
                }
                else
                {
                    await _dialogService.ShowErrorAsync(response.Error ?? "Failed to reset data. Please check your password.");
                }
            }
            catch (Exception ex)
            {
                await _dialogService.ShowErrorAsync(ex.Message, "Error Resetting Data");
            }
            finally
            {
                IsResettingData = false;
            }
        }
    }

    [RelayCommand]
    public async Task DeleteAccountAsync()
    {
        if (IsResettingData || IsDeletingAccount) return;

        var dialog = new PasswordConfirmationDialog(
            title: "Delete Account Permanently",
            message: "This will permanently delete your account, your profile, and all associated financial records from our cloud servers. You will be logged out and cannot recover this data. Are you sure you want to proceed?",
            primaryButtonText: "Delete Account Forever",
            warningTitle: "Critical Danger: Account Deletion",
            warningMessage: "This will completely destroy your account and all cloud data. This action CANNOT be reversed.");

        if (!await dialog.ShowInPaneAsync() || string.IsNullOrWhiteSpace(dialog.ConfirmedPassword))
        {
            return;
        }

        IsDeletingAccount = true;
        using (_busyIndicatorService.BeginBusy("Permanently deleting account..."))
        {
            try
            {
                var response = await _authService.DeleteAccountAsync(dialog.ConfirmedPassword);
                if (response.Success)
                {
                    await _dialogService.ShowMessageAsync(
                        "Account Deleted",
                        "Your account and all personal and financial data have been permanently removed.");
                    _navigationService.NavigateRoot(typeof(Views.LoginPage));
                }
                else
                {
                    await _dialogService.ShowErrorAsync(response.Error ?? "Failed to delete account. Please check your password.");
                }
            }
            catch (Exception ex)
            {
                await _dialogService.ShowErrorAsync(ex.Message, "Error Deleting Account");
            }
            finally
            {
                IsDeletingAccount = false;
            }
        }
    }

    [RelayCommand]
    private void Logout()
    {
        _authService.Logout();
        _navigationService.NavigateRoot(typeof(Views.LoginPage));
    }
}
