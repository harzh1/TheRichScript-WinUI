using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Services;

namespace TheRichScript_WinUI.Views;

public sealed partial class ShellPage
{
    private CancellationTokenSource? _connectSession;
    private Models.ConnectChanges? _lastChanges;

    // The approval response and the long poll can report the same posting.
    private readonly DispatcherTimer postingTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    internal void QueuePostingRefresh()
    {
        if (!IsLoaded || postingTimer.IsEnabled) return;
        postingTimer.Tick += RefreshPostedData;
        postingTimer.Start();
    }

    private void RefreshPostedData(object? sender, object args)
    {
        postingTimer.Stop();
        postingTimer.Tick -= RefreshPostedData;
        if (IsLoaded) App.GetService<IDataCacheService>().Invalidate(DataCacheType.All);
    }

    private void StopConnect()
    {
        postingTimer.Stop();
        postingTimer.Tick -= RefreshPostedData;
        _connectSession?.Cancel();
        _connectSession?.Dispose();
        _connectSession = null;
    }

    internal void StartConnect()
    {
        StopConnect();
        if (!IsLoaded) return;
        _connectSession = new();
        _ = WatchConnectAsync(_connectSession.Token);
    }

    private async Task WatchConnectAsync(CancellationToken token)
    {
        var wait = false;
        var delay = 2;
        while (!token.IsCancellationRequested)
        {
            var seconds = 30;
            try
            {
                var endpoint = "connect/changes";
                if (wait && _lastChanges != null) endpoint += "?since=" + Uri.EscapeDataString(_lastChanges.Revision);
                var result = await App.GetService<IApiService>().GetAsync<Models.ConnectChanges>(endpoint, token);
                if (token.IsCancellationRequested || !IsLoaded) return;
                if (result.StatusCode is 401 or 404) return;
                if (result.Success && result.Data is { } changes)
                {
                    var previous = _lastChanges;
                    delay = 2;
                    wait = changes.SupportsWait;
                    if (wait) seconds = 1;
                    if (previous != changes)
                    {
                        _lastChanges = changes;
                        if (previous?.Pending != changes.Pending)
                            SettingsItem.InfoBadge = changes.Pending > 0 ? new InfoBadge { Value = changes.Pending } : null;
                        if (changes.Pending == 0) ConnectNotice.IsOpen = false;
                        if (previous != null && changes.PostedRevision != previous.PostedRevision)
                            QueuePostingRefresh();
                        if (previous != null && changes.Pending > previous.Pending)
                        {
                            if (ContentFrame.Content is not SettingsPage) ConnectNotice.IsOpen = true;
                            ConnectNotifications.Show();
                        }
                        if (ContentFrame.Content is SettingsPage page) await page.RefreshConnectedAppsAsync();
                    }
                }
                else if (result.StatusCode != 429) seconds = delay = Math.Min(60, delay * 2);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception) { seconds = delay = Math.Min(60, delay * 2); }
            try { await Task.Delay(TimeSpan.FromSeconds(seconds), token); }
            catch (OperationCanceledException) { return; }
        }
    }

    private void ReviewConnect_Click(object sender, RoutedEventArgs e) => ReviewConnect();

    internal void ReviewConnect()
    {
        if (Editing || ViewModel.IsBusy || !IsLoaded) return;
        Navigate("Settings");
        DispatcherQueue.TryEnqueue(() =>
        {
            if (IsLoaded && ContentFrame.Content is SettingsPage page)
            {
                ConnectNotice.IsOpen = false;
                page.OpenConnectedApps();
            }
        });
    }
}
