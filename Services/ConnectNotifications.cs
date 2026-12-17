using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace TheRichScript_WinUI.Services;

internal static class ConnectNotifications
{
    private static AppNotificationManager? _manager;
    private static bool _review;

    internal static bool Available => _manager != null;

    internal static void Register()
    {
        if (_manager != null || !App.GetService<ISettingsService>().Settings.ConnectAlerts) return;
        try
        {
            var manager = AppNotificationManager.Default;
            manager.NotificationInvoked += OnClick;
            try { manager.Register(); }
            catch { manager.NotificationInvoked -= OnClick; throw; }
            _manager = manager;
            _review = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs().Kind ==
                Microsoft.Windows.AppLifecycle.ExtendedActivationKind.AppNotification;
            App.MainWindowInstance.Closed += (_, _) =>
            {
                manager.NotificationInvoked -= OnClick;
                try { manager.Unregister(); } catch { }
            };
        }
        catch { /* Keep the in-app review badge available. */ }
    }

    private static void OnClick(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        if (!args.Arguments.ContainsKey("review")) return;
        App.MainWindowInstance.DispatcherQueue.TryEnqueue(() =>
        {
            App.MainWindowInstance.Activate();
            _review = true;
            TryReview();
        });
    }

    internal static void TryReview()
    {
        if (!_review || Views.ShellPage.Current is not { IsLoaded: true } shell) return;
        _review = false;
        shell.ReviewConnect();
    }

    internal static void Show()
    {
        if (_manager == null || !App.GetService<ISettingsService>().Settings.ConnectAlerts) return;
        try
        {
            var notice = new AppNotificationBuilder().AddArgument("review", "connect")
                .AddText("RichScript Connect").AddText("A request is ready for review.").BuildNotification();
            notice.Tag = "connect";
            notice.Expiration = DateTimeOffset.UtcNow.AddMinutes(15);
            _manager.Show(notice);
        }
        catch { /* Windows can suppress notifications. */ }
    }
}
