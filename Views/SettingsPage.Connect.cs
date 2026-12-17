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
            ConnectStatus.Text = "To connect, add this MCP server in your agent and sign in with RichScript.";
            ConnectRows.Children.Add(new TextBox { Text = data.Resource, IsReadOnly = true, Header = "Server address" });
            ConnectRows.Children.Add(Label($"Awaiting review ({data.Pending.Length})", true));
            foreach (var request in data.Pending)
            {
                var grant = data.Connections.First(c => c.Id == request.ConnectionId);
                ConnectRows.Children.Add(Label($"{grant.ClientName} · {Humanize(request.Tool)} · expires {request.ExpiresAt.LocalDateTime:t}"));
                AddActions(("Review", async () =>
                {
                    if (await new ConnectForm(grant, request).ShowInPaneAsync())
                        App.GetService<IDataCacheService>().Invalidate(DataCacheType.All);
                }), ("Reject", async () =>
                {
                    if (await App.GetService<IDialogService>().ShowConfirmationAsync("Reject request?",
                        $"{grant.ClientName} · {Humanize(request.Tool)}", "Reject"))
                        Check(await App.GetService<IApiService>().PostAsync<JsonElement>($"connect/requests/{request.Id}",
                            new { approve = false, request.Fingerprint }));
                }));
            }
            ConnectRows.Children.Add(Label($"Connected apps ({data.Connections.Length})", true));
            foreach (var grant in data.Connections)
            {
                ConnectRows.Children.Add(Label($"{grant.ClientName} · connected {grant.ActivatedAt.LocalDateTime:g} · expires {grant.ExpiresAt.LocalDateTime:d}", true));
                ConnectRows.Children.Add(Label(string.Join(" · ", grant.Scopes.Select(s => data.Permissions.GetValueOrDefault(s, s)))));
                if (grant.Policy is { } policy)
                    ConnectRows.Children.Add(Label($"Automatic expenses up to {policy.Currency} {policy.PerExpense} each, {policy.Daily} per UTC day."));
                AddActions(("Manage access", async () =>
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
            if (data.History.Length > 0) ConnectRows.Children.Add(Label("Recent activity", true));
            foreach (var item in data.History)
                ConnectRows.Children.Add(Label($"{item.CreatedAt.LocalDateTime:g} · {item.Connection.ClientName} · {Humanize(item.Tool)} · {Humanize(item.Event)}"));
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

    private void AddActions(params (string Caption, Func<Task> Run)[] items)
    {
        var row = new WrapRow { Distribute = false };
        foreach (var (caption, run) in items)
        {
            var button = new Button { Content = caption };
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
                if (ShellPage.Current is { } shell) await shell.CheckConnectAsync(settingsRefreshed: true);
            };
            row.Children.Add(button);
        }
        ConnectRows.Children.Add(row);
    }
}
