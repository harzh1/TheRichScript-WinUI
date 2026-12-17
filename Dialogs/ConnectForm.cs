using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.Dialogs;

// Uses the same dismissible editor pane as a manual transaction. Only the signed-in owner
// receives the preview. Submitting sends its fingerprint, never editable posting data.
internal sealed class ConnectForm : UserControl, IEntryForm
{
    public string Title { get; }
    public string PrimaryButtonText { get; }

    private readonly AgentGrant _grant;
    private readonly AgentRequest? _request;
    private readonly StackPanel _body = new() { Spacing = 12 };
    private readonly CheckBox _confirm = new();
    private readonly Dictionary<string, CheckBox> _permissions = new();
    private readonly ComboBox _account = new() { Header = "Account", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _perEntry = new() { Header = "Maximum per expense", PlaceholderText = "25.00" };
    private readonly TextBox _daily = new() { Header = "Maximum per UTC day", PlaceholderText = "100.00" };
    private readonly List<Asset> _assets = [];

    internal static string Humanize(string value) =>
        Regex.Replace(value, "([a-z])([A-Z])", "$1 $2").Replace('_', ' ').ToLowerInvariant();

    internal static TextBlock Label(string text, bool heading = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap,
        FontWeight = heading ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal
    };

    private static string Display(JsonElement value) =>
        Regex.Replace(value.ToString(), @"[\p{Cc}\p{Cf}]", " ");

    internal static string Amount(JsonElement item) =>
        item.TryGetProperty("amount", out var amount) && item.TryGetProperty("currency", out var currency)
            ? $"{Display(currency)} {Display(amount)}" : "";

    private void AddDetails(JsonElement item)
    {
        var amount = Amount(item);
        if (amount.Length > 0)
        {
            var heading = Label(amount, true);
            heading.FontSize = 22;
            _body.Children.Add(heading);
        }
        foreach (var field in item.EnumerateObject())
        {
            if (amount.Length > 0 && field.Name is "currency" or "amount") continue;
            if (field.Name is "balance" or "destinationBalance" &&
                field.Value.ValueKind == JsonValueKind.Object &&
                field.Value.TryGetProperty("before", out var before) && field.Value.TryGetProperty("after", out var after))
            {
                var caption = field.Name == "balance" ? "Account balance" : "Destination balance";
                _body.Children.Add(Label($"{caption}  {Display(before)} → {Display(after)}", true));
                continue;
            }
            var key = Humanize(field.Name);
            var title = char.ToUpperInvariant(key[0]) + key[1..];
            if (field.Value.ValueKind == JsonValueKind.Object)
            {
                _body.Children.Add(Label(title, true));
                AddDetails(field.Value);
                continue;
            }
            var value = field.Value.ValueKind == JsonValueKind.Null ? "—" : Display(field.Value);
            if (field.Name == "id" || field.Name.EndsWith("Id"))
            {
                if (field.Value.ValueKind != JsonValueKind.Null)
                    _body.Children.Add(new Expander { Header = title, Content = Label(value), HorizontalAlignment = HorizontalAlignment.Stretch });
                continue;
            }
            _body.Children.Add(Label($"{title} · {value}", field.Name is "amount" or "currency" or "account" or "destination"));
        }
    }

    public ConnectForm(AgentGrant grant, AgentRequest request)
    {
        _grant = grant;
        _request = request;
        Title = "Review request";
        PrimaryButtonText = "Approve";
        Content = _body;
        _body.Children.Add(Label($"{grant.ClientName} · {Humanize(request.Tool)}", true));
        _body.Children.Add(Label($"Expires {request.ExpiresAt.LocalDateTime:g}"));
        if (request.Tool is "create_subscription" or "create_scheduled_transaction")
            _body.Children.Add(Label("Future entries will be recorded automatically on this schedule.", true));
        for (int i = 0; i < request.Preview.Length; i++)
        {
            if (request.Preview.Length > 1) _body.Children.Add(Label($"Entry {i + 1} of {request.Preview.Length}", true));
            AddDetails(request.Preview[i]);
        }
        _confirm.Content = Label("I reviewed the details and want to record this change.");
        _body.Children.Add(_confirm);
    }

    public ConnectForm(AgentGrant grant, Dictionary<string, string> descriptions, List<Asset> assets)
    {
        _grant = grant;
        Title = "Manage access";
        PrimaryButtonText = "Save";
        Content = _body;
        _body.Children.Add(Label(grant.ClientName, true));
        _body.Children.Add(Label("Saving cancels pending requests. Reconnect to restore a permission you remove."));
        foreach (var key in grant.Scopes)
        {
            var check = new CheckBox { Content = Label(descriptions.GetValueOrDefault(key, key)), IsChecked = true };
            _permissions.Add(key, check);
            _body.Children.Add(check);
        }
        if (!_permissions.TryGetValue("entries:write", out var entries)) return;
        _confirm.Content = Label("Automatically record individual expenses within both limits");
        _confirm.IsChecked = grant.Policy != null;
        _body.Children.Add(_confirm);
        _assets = assets.Where(a => a.DeletedAt == null && !string.IsNullOrEmpty(a.Currency)).ToList();
        _account.ItemsSource = _assets.Select(a => $"{a.Name} ({a.Currency})").ToArray();
        _account.SelectedIndex = _assets.FindIndex(a => a.Id == grant.Policy?.AssetId);
        _perEntry.Text = grant.Policy?.PerExpense ?? "";
        _daily.Text = grant.Policy?.Daily ?? "";
        var limits = new StackPanel { Spacing = 8 };
        limits.Children.Add(Label("Use the account currency and a decimal point. Limits apply to this connection only. Larger expenses still require approval."));
        limits.Children.Add(_account);
        limits.Children.Add(_perEntry);
        limits.Children.Add(_daily);
        _body.Children.Add(limits);
        void ShowLimits(object? sender, RoutedEventArgs? e)
        {
            _confirm.IsEnabled = entries.IsChecked == true;
            limits.Visibility = _confirm.IsEnabled && _confirm.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }
        entries.Click += ShowLimits;
        _confirm.Click += ShowLimits;
        ShowLimits(null, null);
    }

    public async ValueTask<bool> SubmitAsync()
    {
        var api = App.GetService<IApiService>();
        ApiResponse<JsonElement> result;
        if (_request != null)
        {
            if (_request.ExpiresAt <= DateTimeOffset.UtcNow)
                throw new InvalidOperationException("This request expired. Close this pane and ask the app to send it again.");
            if (_confirm.IsChecked != true) throw new InvalidOperationException("Confirm the details before approving.");
            result = await api.PostAsync<JsonElement>($"connect/requests/{_request.Id}",
                new { approve = true, _request.Fingerprint });
        }
        else
        {
            var scopes = _permissions.Where(p => p.Value.IsChecked == true).Select(p => p.Key).ToArray();
            if (scopes.Length == 0) throw new InvalidOperationException("Keep a permission or disconnect the app.");
            ExpensePolicy? policy = null;
            if (scopes.Contains("entries:write") && _confirm.IsChecked == true)
            {
                if (!Regex.IsMatch(_perEntry.Text.Trim(), @"^(0|[1-9]\d{0,14})(\.\d{1,4})?$") ||
                    !Regex.IsMatch(_daily.Text.Trim(), @"^(0|[1-9]\d{0,14})(\.\d{1,4})?$"))
                    throw new InvalidOperationException("Enter both limits using a decimal point, for example 25.50.");
                if (_account.SelectedIndex < 0) throw new InvalidOperationException("Select an account.");
                var asset = _assets[_account.SelectedIndex];
                policy = new(asset.Id, asset.Currency!, _perEntry.Text.Trim(), _daily.Text.Trim());
            }
            result = await api.PutAsync<JsonElement>($"connect/{_grant.Id}", new { scopes, policy });
        }
        if (!result.Success) throw new InvalidOperationException(result.Error ?? "Could not save changes. Refresh and try again.");
        return true;
    }
}
