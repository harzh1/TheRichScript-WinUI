using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TheRichScript_WinUI.Models;

namespace TheRichScript_WinUI.Services;

public static class CountryCurrencyData
{
    public sealed class Catalog
    {
        public List<CountryInfo> Countries { get; set; } = [];
        public List<CurrencyInfo> Currencies { get; set; } = [];
    }

    private static readonly SemaphoreSlim Gate = new(1);
    private static Catalog _catalog = new();
    private static Dictionary<string, CurrencyInfo> _byCode = new(StringComparer.OrdinalIgnoreCase);
    private static string? _origin;

    public static IReadOnlyList<CountryInfo> AllCountries => _catalog.Countries;
    public static IReadOnlyList<CurrencyInfo> AllCurrencies => _catalog.Currencies;
    public static bool IsReady => _catalog.Countries.Count > 0;

    public static CountryInfo? FindCountry(string? value)
    {
        var key = value?.Trim();
        if (string.Equals(key, "UK", StringComparison.OrdinalIgnoreCase)) key = "GB";
        return AllCountries.FirstOrDefault(c => c.Code.Equals(key, StringComparison.OrdinalIgnoreCase)
            || c.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    public static CurrencyInfo? FindCurrency(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var key = value.Trim();
        return _byCode.GetValueOrDefault(key) ??
            AllCurrencies.FirstOrDefault(c => c.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    public static string GetCurrencySymbol(string? code) =>
        FindCurrency(code)?.Symbol ?? (string.IsNullOrWhiteSpace(code) ? "" : code.Trim().ToUpperInvariant() + " ");

    private static bool Accept(Catalog? data)
    {
        if (data?.Countries is not { Count: > 0 } || data.Currencies is not { Count: > 0 }) return false;
        var index = new Dictionary<string, CurrencyInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in data.Currencies)
        {
            if (item?.Code?.Length != 3 || string.IsNullOrWhiteSpace(item.Name)
                || string.IsNullOrWhiteSpace(item.Symbol) || item.Decimals is < 0 or > 4
                || !index.TryAdd(item.Code, item)) return false;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var country in data.Countries)
        {
            if (country?.Code?.Length != 2 || string.IsNullOrWhiteSpace(country.Name)
                || string.IsNullOrWhiteSpace(country.DefaultCurrency)
                || !index.ContainsKey(country.DefaultCurrency) || !seen.Add(country.Code)) return false;
            country.FlagEmoji = CountryInfo.GetFlagEmoji(country.Code);
        }
        _byCode = index;
        _catalog = data;
        return true;
    }

    public static string FormatAmount(double amount, string? code)
    {
        int digits = FindCurrency(code)?.Decimals ?? 2;
        // Preserve sub-minor-unit ledger amounts without displaying floating-point noise.
        if (Math.Round(amount, digits) != Math.Round(amount, 4)) digits = 4;
        return amount.ToString($"N{digits}");
    }

    // Cache only public reference data, separately for each configured backend.
    public static async Task<bool> LoadAsync(IApiService api, AppSettings settings)
    {
        await Gate.WaitAsync();
        try
        {
            var origin = settings.ApiBaseUrl.TrimEnd('/');
            if (_origin == origin && IsReady) return true;
            _origin = origin;
            _catalog = new();
            _byCode = new(StringComparer.OrdinalIgnoreCase);
            string? path = null;
            try
            {
                var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(origin)));
                path = AppStorageHelper.GetFilePath($"reference-v1-{hash}.json");
                if (File.Exists(path))
                {
                    var data = JsonSerializer.Deserialize<Catalog>(await File.ReadAllTextAsync(path));
                    if (Accept(data) && File.GetLastWriteTimeUtc(path) > DateTime.UtcNow.AddHours(-1))
                        return true;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }

            try
            {
                var response = await api.GetAsync<Catalog>("reference-data").WaitAsync(TimeSpan.FromSeconds(6));
                if (response.Success && Accept(response.Data) && path != null)
                {
                    await File.WriteAllTextAsync(path + ".tmp", JsonSerializer.Serialize(_catalog));
                    File.Move(path + ".tmp", path, true);
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
            return IsReady;
        }
        finally
        {
            settings.CurrencySymbol = GetCurrencySymbol(settings.PreferredCurrency);
            Gate.Release();
        }
    }
}
