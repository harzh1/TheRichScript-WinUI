using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Controls;
using TheRichScript_WinUI.Dialogs;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.Services;
using static TheRichScript_WinUI.Dialogs.ConnectForm;

namespace TheRichScript_WinUI.Views;

public sealed partial class SettingsPage
{
    private int _connectVersion;
    private bool _changingAccess;

    private void ClearConnectedApps()
    {
        _connectVersion++;
        ConnectRows.Children.Clear();
        ConnectStatus.Text = "";
    }

    private void ConnectToggle_Click(object sender, RoutedEventArgs e)
    {
        if (ConnectToggle.IsChecked == true) _ = RefreshConnectedAppsAsync();
        else ClearConnectedApps();
    }

    internal void OpenConnectedApps()
    {
        ConnectToggle.IsChecked = true;
        _ = RefreshConnectedAppsAsync();
        ConnectToggle.StartBringIntoView();
    }

    private void RefreshConnect_Click(object sender, RoutedEventArgs e) => _ = RefreshConnectedAppsAsync();

    internal async Task RefreshConnectedAppsAsync()
    {
        if (!IsLoaded || ConnectToggle.IsChecked != true || _changingAccess) return;
        var version = ++_connectVersion;
        if (ConnectRows.Children.Count == 0) ConnectStatus.Text = "Loading connected apps…";
        try
        {
            var result = await App.GetService<IApiService>().GetAsync<ConnectOverview>("connect");
            if (version != _connectVersion || !IsLoaded) return;
            ConnectRows.Children.Clear();
            if (!result.Success || result.Data == null)
            {
                ConnectStatus.Text = result.StatusCode == 404 ? "RichScript Connect is not enabled on this server." :
                    "Couldn't load connected apps. Try refreshing.";
                return;
            }
            var data = result.Data;
            ConnectStatus.Text = data.Pending.Length > 0 ? $"Awaiting review ({data.Pending.Length})" :
                data.Connections.Length == 0 ? "No apps connected. Add the server below in your agent, then sign in." :
                "You're up to date. No requests need review.";
            foreach (var request in data.Pending)
            {
                var grant = data.Connections.First(c => c.Id == request.ConnectionId);
                var card = new ConnectCard(grant.ClientName, $"Expires {request.ExpiresAt.LocalDateTime:dd MMM} · {request.ExpiresAt.LocalDateTime:t}");
                ConnectRows.Children.Add(card);
                var summary = request.Preview.Length == 1 ? Amount(request.Preview[0]) :
                    $"{request.Preview.Length} entries";
                var action = Humanize(request.Tool);
                if (string.IsNullOrWhiteSpace(action)) action = "Request";
                var title = Label($"{char.ToUpperInvariant(action[0])}{action[1..]}  ·  {summary}".TrimEnd(' ', '·'), true);
                title.FontSize = 16;
                card.Rows.Children.Add(title);
                if (request.Preview.Length == 1)
                {
                    var item = request.Preview[0];
                    var details = new List<string>();
                    foreach (var key in new[] { "account", "destination", "description" })
                        if (item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String)
                            details.Add(System.Text.RegularExpressions.Regex.Replace(value.ToString(), @"[\p{Cc}\p{Cf}]", " "));
                    if (details.Count > 0)
                    {
                        var detail = Label(string.Join(" · ", details));
                        detail.MaxLines = 2;
                        detail.TextTrimming = TextTrimming.CharacterEllipsis;
                        card.Rows.Children.Add(detail);
                    }
                }
                AddActions(card.Actions, ("Review", async () =>
                {
                    if (await new ConnectForm(grant, request).ShowInPaneAsync())
                        ShellPage.Current?.QueuePostingRefresh();
                }), ("Reject", async () =>
                {
                    if (await App.GetService<IDialogService>().ShowConfirmationAsync("Reject request?",
                        $"{grant.ClientName} · {Humanize(request.Tool)}", "Reject"))
                        Check(await App.GetService<IApiService>().PostAsync<JsonElement>($"connect/requests/{request.Id}",
                            new { approve = false, request.Fingerprint }));
                }));
            }
            if (data.Connections.Length > 0) ConnectRows.Children.Add(Label($"App permissions ({data.Connections.Length})", true));
            foreach (var grant in data.Connections)
            {
                var last = grant.LastUsedAt is { } used ? $"Last used {used.LocalDateTime:g}" : "No recent use";
                var card = new ConnectCard(grant.ClientName, $"Connected {grant.ActivatedAt.LocalDateTime:d} · {last} · Expires {grant.ExpiresAt.LocalDateTime:d}");
                ConnectRows.Children.Add(card);
                if (grant.Registered is bool registered)
                    card.Rows.Children.Add(Label(registered ? "Registered by RichScript" : "Unverified app · Read only", true));
                card.Rows.Children.Add(Label(string.Join(" · ", grant.Scopes.Select(s => data.Permissions.GetValueOrDefault(s, s)))));
                if (grant.Policy is { } policy)
                    card.Rows.Children.Add(Label($"Automatic expenses up to {policy.Currency} {policy.PerExpense} each, {policy.Daily} per UTC day."));
                else if (grant.Scopes.Any(s => s.EndsWith(":write"))) card.Rows.Children.Add(Label("Approval required for every change."));
                AddActions(card.Actions, ("Manage access", async () =>
                {
                    List<Asset> assets = grant.Scopes.Contains("entries:write")
                        ? await App.GetService<IDataCacheService>().GetAssetsAsync() : [];
                    if (IsLoaded) await new ConnectForm(grant, data.Permissions, assets).ShowInPaneAsync();
                }), ("Disconnect", async () =>
                {
                    if (await App.GetService<IDialogService>().ShowConfirmationAsync($"Disconnect {grant.ClientName}?",
                        "Access ends immediately and pending requests are cancelled. Existing entries and schedules stay in your account.", "Disconnect"))
                        Check(await App.GetService<IApiService>().DeleteAsync<JsonElement>($"connect/{grant.Id}"));
                }));
            }
            var address = new TextBox { Text = data.Resource, IsReadOnly = true, Header = "MCP server address" };
            var copy = new Button { Content = "Copy address" };
            copy.Click += (_, _) =>
            {
                try
                {
                    var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
                    package.SetText(data.Resource);
                    Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
                    copy.Content = "Copied";
                }
                catch { ConnectStatus.Text = "Select the server address and press Ctrl+C."; }
            };
            var setup = new StackPanel { Spacing = 8 };
            setup.Children.Add(address);
            setup.Children.Add(copy);
            ConnectRows.Children.Add(new Expander { Header = "Connect another app", Content = setup,
                IsExpanded = data.Connections.Length == 0, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch });
            var settings = App.GetService<ISettingsService>();
            var alerts = new CheckBox { Content = Label("Windows notifications for new requests while RichScript is running"),
                IsChecked = settings.Settings.ConnectAlerts };
            alerts.Click += (_, _) =>
            {
                settings.Settings.ConnectAlerts = alerts.IsChecked == true;
                settings.SaveSettings();
                ConnectNotifications.Register();
                if (settings.Settings.ConnectAlerts && !ConnectNotifications.Available)
                    ConnectStatus.Text = "Windows notifications are unavailable. New requests still appear in Settings.";
            };
            ConnectRows.Children.Add(alerts);
            if (data.History.Length > 0)
            {
                var recent = new Expander { Header = "Recent activity", HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch };
                recent.Expanding += (_, _) =>
                {
                    if (recent.Content != null) return;
                    var list = new StackPanel { Spacing = 12 };
                    foreach (var item in data.History)
                    {
                        var row = new StackPanel { Spacing = 2 };
                        row.Children.Add(Label($"{item.Connection.ClientName} · {Humanize(item.Event)}  {item.Amount}", true));
                        row.Children.Add(Label($"{Humanize(item.Tool)} · {item.CreatedAt.LocalDateTime:g}"));
                        list.Children.Add(row);
                    }
                    recent.Content = list;
                };
                ConnectRows.Children.Add(recent);
            }
        }
        catch (Exception)
        {
            if (version != _connectVersion || !IsLoaded) return;
            ConnectRows.Children.Clear();
            ConnectStatus.Text = "Couldn't load connected apps. Try refreshing.";
        }
    }

    private static void Check(ApiResponse<JsonElement> result)
    {
        if (!result.Success) throw new InvalidOperationException(result.Error ?? "Request failed. Refresh and try again.");
    }

    private void AddActions(StackPanel host, params (string Caption, Func<Task> Run)[] items)
    {
        var row = new WrapRow { Distribute = false };
        foreach (var (caption, run) in items)
        {
            var button = new Button { Content = caption, Style = (Style)Application.Current.Resources[
                caption == "Review" ? "SmallHeaderAccentButtonStyle" : "SmallHeaderButtonStyle"] };
            button.Click += async (_, _) =>
            {
                if (_changingAccess) return;
                _changingAccess = true;
                _connectVersion++;
                string? failure = null;
                try { await run(); }
                catch (Exception ex) { failure = ex.Message; }
                finally { _changingAccess = false; }
                if (!IsLoaded) return;
                await RefreshConnectedAppsAsync();
                if (failure != null && IsLoaded) ConnectStatus.Text = failure;
                ShellPage.Current?.StartConnect();
            };
            row.Children.Add(button);
        }
        host.Children.Add(row);
    }
}
