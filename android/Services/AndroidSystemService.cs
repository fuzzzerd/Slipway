using Android.App.Usage;
using Android.Content;
using Android.Content.PM;
using Android.Media.Session;
using Android.OS;
using Slipway.Models;
using Slipway.Services.Device;

namespace Slipway.Services;

internal sealed class AndroidSystemService(SlipwayApplication app, UserManager users, PackageManager packages, LauncherSettings settings)
{
    internal Clock Clock { get; } = new(app, packages);
    internal DailyActivity Activity { get; } = new(app.Require<UsageStatsManager>(Context.UsageStatsService), app.Permissions);
    internal MediaPlayback Playback { get; } = new(app.Require<MediaSessionManager>(Context.MediaSessionService), users, app.Permissions);
    internal NotificationBadges Notifications => app.Notifications;
    internal Permissions Permissions => app.Permissions;
    internal Wallpaper Wallpaper { get; } = new(app);
    internal RailFeedback Feedback { get; } = new(app);

    internal bool IsDark => settings.Theme switch
    {
        ThemeChoice.System => Wallpaper.SystemDark,
        ThemeChoice.Dark => true,
        ThemeChoice.Light => false,
        _ => throw new InvalidOperationException($"Unknown theme: {settings.Theme}")
    };

    internal void UpdateObservers(bool homeVisible, bool launcherVisible)
    {
        var usage = homeVisible && settings.ShowDailyActivity && Permissions.UsageGranted;
        Clock.SetActive(homeVisible && settings.ShowClock || usage);
        Activity.SetActive(usage);
        Playback.SetActive(homeVisible && settings.NowPlayingEnabled && Permissions.NotificationsGranted);
        Notifications.SetActive(launcherVisible && settings.NotificationDotsEnabled && Permissions.NotificationsGranted);
        Wallpaper.SetActive(homeVisible && settings.ShowWallpaper);
    }
}
