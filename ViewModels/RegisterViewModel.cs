using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.ViewModels;

public partial class RegisterViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    private string firstName = string.Empty;

    [ObservableProperty]
    private string lastName = string.Empty;

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    [ObservableProperty]
    private CountryInfo? selectedCountry;

    [ObservableProperty]
    private CurrencyInfo? selectedCurrency;

    [ObservableProperty]
    private bool catalogUnavailable = !CountryCurrencyData.IsReady;

    internal async Task WaitForCatalogAsync()
    {
        if (!CatalogUnavailable || !await App.CatalogReady || !CatalogUnavailable) return;
        ApplyCatalog();
    }

    [RelayCommand]
    private async Task RetryCatalogAsync()
    {
        CatalogUnavailable = !await CountryCurrencyData.LoadAsync(
            App.GetService<IApiService>(), App.GetService<ISettingsService>().Settings);
        ApplyCatalog();
    }

    private void ApplyCatalog()
    {
        CatalogUnavailable = !CountryCurrencyData.IsReady;
        OnPropertyChanged(nameof(AvailableCountries));
        OnPropertyChanged(nameof(AvailableCurrencies));
        SelectedCountry = CountryCurrencyData.FindCountry("IN") ?? AvailableCountries.FirstOrDefault();
        ErrorMessage = CatalogUnavailable ? "Country and currency choices are unavailable. Check your connection and retry." : null;
    }

    public IReadOnlyList<CountryInfo> AvailableCountries => CountryCurrencyData.AllCountries;
    public IReadOnlyList<CurrencyInfo> AvailableCurrencies => CountryCurrencyData.AllCurrencies;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string? errorMessage;

    public RegisterViewModel(
        IAuthService authService,
        INavigationService navigationService)
    {
        _authService = authService;
        _navigationService = navigationService;

        SelectedCountry = CountryCurrencyData.FindCountry("IN") ?? AvailableCountries.FirstOrDefault();
    }

    partial void OnSelectedCountryChanged(CountryInfo? value)
    {
        if (value != null && !string.IsNullOrWhiteSpace(value.DefaultCurrency))
        {
            var matchedCurrency = CountryCurrencyData.FindCurrency(value.DefaultCurrency);
            if (matchedCurrency != null)
            {
                SelectedCurrency = matchedCurrency;
            }
        }
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        ErrorMessage = null;
        if (SelectedCountry == null || SelectedCurrency == null)
        {
            ErrorMessage = "Select a country and currency before registering.";
            return;
        }

        if (string.IsNullOrWhiteSpace(FirstName))
        {
            ErrorMessage = "First name is required.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Email))
        {
            ErrorMessage = "Email address is required.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Password) || Password.Length < 6)
        {
            ErrorMessage = "Password must be at least 6 characters.";
            return;
        }

        IsLoading = true;

        try
        {
            var req = new RegisterRequest
            {
                FirstName = FirstName.Trim(),
                LastName = string.IsNullOrWhiteSpace(LastName) ? null : LastName.Trim(),
                Email = Email.Trim(),
                Password = Password,
                Country = SelectedCountry.Code,
                Currency = SelectedCurrency.Code
            };

            var response = await _authService.RegisterAsync(req);
            if (response.Success)
            {
                _navigationService.NavigateRoot(typeof(Views.ShellPage));
            }
            else
            {
                ErrorMessage = response.Error ?? "Registration failed.";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void NavigateToLogin()
    {
        _navigationService.NavigateRoot(typeof(Views.LoginPage));
    }
}
