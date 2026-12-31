using Android.App;
using Android.OS;
using Android.Service.Notification;
using Slipway.Models;
using Slipway.Services.Device;

namespace Slipway.Platform;

[Service(Name = ComponentClassName, Label = "Slipway", Exported = true,
    Permission = Android.Manifest.Permission.BindNotificationListenerService)]
[IntentFilter(["android.service.notification.NotificationListenerService"])]
public sealed class NotificationListener : NotificationListenerService
{
    // Android stores the user's notification access grant against this component name. Only the class half is
    // fixed here; the package half comes from the running app, so debug builds register it under their own id.
    internal const string ComponentClassName = "org.slipway.launcher.NotificationDotListener";

    private SlipwayApplication App => (SlipwayApplication)Application!;
    private NotificationBadges Notifications => App.Notifications;
    private readonly Handler mainHandler = new(Looper.MainLooper!);
    private bool changeQueued;

    public override void OnListenerConnected()
    {
        base.OnListenerConnected();
        Notifications.Connect(this);
    }

    public override void OnListenerDisconnected()
    {
        Notifications.Disconnect(this);
        base.OnListenerDisconnected();
    }

    public override void OnDestroy()
    {
        Notifications.Disconnect(this);
        mainHandler.RemoveCallbacksAndMessages(null);
        mainHandler.Dispose();
        base.OnDestroy();
    }

    public override void OnNotificationPosted(StatusBarNotification? notification) => QueueChange();
    public override void OnNotificationRemoved(StatusBarNotification? notification) => QueueChange();
    public override void OnNotificationRankingUpdate(RankingMap? rankingMap) => QueueChange();

    private void QueueChange()
    {
        if (changeQueued || !Notifications.IsObserved(this))
        {
            return;
        }

        // A post or removal can also change ranking. Read once after the callbacks settle.
        changeQueued = true;
        mainHandler.PostDelayed(() =>
        {
            changeQueued = false;
            Notifications.NotifyChanged(this);
        }, 100);
    }

    internal IReadOnlySet<LauncherAppIdentity> ReadBadgeApps()
    {
        var badgeApps = new HashSet<LauncherAppIdentity>();
        try
        {
            var rankings = CurrentRanking;
            if (rankings is null)
            {
                return badgeApps;
            }

            using var ranking = new Ranking();
            foreach (var activeNotification in GetActiveNotifications() ?? [])
            {
                using var notification = activeNotification;
                if (notification.Key is not { } key || notification.PackageName is not { } packageName ||
                    notification.User is not { } user)
                {
                    continue;
                }

                using var details = notification.Notification;
                // Group summaries repeat their children; channel ranking controls badge eligibility.
                if (details is null || details.Flags.HasFlag(NotificationFlags.GroupSummary) ||
                    !rankings.GetRanking(key, ranking) || !ranking.CanShowBadge())
                {
                    continue;
                }

                var profileSerial = App.Users.GetSerialNumberForUser(user);
                if (profileSerial >= 0)
                {
                    badgeApps.Add(new LauncherAppIdentity(profileSerial, packageName));
                }
            }
        }
        catch (Java.Lang.SecurityException)
        {
            // Access can be withdrawn while reading notifications.
            App.Permissions.RefreshNotificationAccess();
            badgeApps.Clear();
        }

        return badgeApps;
    }
}
