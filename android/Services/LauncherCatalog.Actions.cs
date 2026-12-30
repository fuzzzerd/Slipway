using Android.Content;
using Android.OS;
using Android.Util;
using Android.Widget;
using Slipway.Models;

namespace Slipway.Services;

internal sealed partial class LauncherCatalog
{
    private AppTarget? FindApp(string entryId) => Current.Find(entryId)?.Target as AppTarget;
    internal bool ContainsApp(string entryId) => FindApp(entryId) is not null;
    internal void LaunchApp(string entryId) => Run(FindApp(entryId), StartApp);
    internal void LaunchCurrentProfileApp(string packageName) => LaunchPackage(packageName, reader.CurrentProfileSerial);

    internal void Launch(string entryId)
    {
        switch (Current.Find(entryId)?.Target)
        {
            case AppTarget app: Run(app, StartApp); break;
            case ShortcutTarget shortcut: Run(shortcut, StartShortcut); break;
            case null: Unavailable(); break;
            default: throw new InvalidOperationException("Unknown launcher target.");
        }
    }

    internal void LaunchPackage(string packageName, long? profileSerial)
    {
        // Never guess which activity or profile to open for an ambiguous package.
        var matches = Current.All.Select(entry => entry.Target).OfType<AppTarget>().Where(target =>
            target.App.PackageName == packageName && (profileSerial is null || target.App.ProfileSerial == profileSerial));
        Run(matches.Take(2).ToArray() is [var match] ? match : null, StartApp);
    }

    private void StartApp(AppTarget target, UserHandle profile)
    {
        using var component = new ComponentName(target.App.PackageName, target.ActivityName);
        apps.StartMainActivity(component, profile, null, null);
    }

    internal void OpenAppInfo(string entryId) => Run(FindApp(entryId), (target, profile) =>
    {
        using var component = new ComponentName(target.App.PackageName, target.ActivityName);
        apps.StartAppDetailsActivity(component, profile, null, null);
    });

    private void StartShortcut(ShortcutTarget target, UserHandle profile) =>
        apps.StartShortcut(target.App.PackageName, target.ShortcutId, null, null, profile);

    internal void OpenShortcut(string entryId, string id) =>
        RunMenuAction(entryId, id, (target, profile, _) => StartShortcut(target, profile));

    internal void PinShortcut(string entryId, string id) => RunMenuAction(entryId, id, (target, profile, pins) =>
    {
        if (pins.Add(target.ShortcutId))
        {
            apps.PinShortcuts(target.App.PackageName, pins.ToArray(), profile);
        }
        RequestRefresh();
    });

    private void RunMenuAction(string entryId, string id, Action<ShortcutTarget, UserHandle, HashSet<string>> execute) =>
        Run(FindApp(entryId), (publisher, profile) =>
        {
            if (reader.ReadPinsForMenuShortcut(profile, publisher, id) is not { } pins)
            {
                Unavailable();
                return;
            }
            execute(new(publisher.App, id), profile, pins);
        });

    private void Run<T>(T? target, Action<T, UserHandle> execute) where T : LaunchTarget
    {
        try
        {
            if (target is not null && reader.Profile(target.App) is { } profile)
            {
                execute(target, profile);
                return;
            }
        }
        catch (Exception error) when (error is ActivityNotFoundException or Java.Lang.SecurityException or Java.Lang.IllegalStateException)
        {
            Log.Warn(nameof(LauncherCatalog), $"Android rejected the launcher action: {error.Message}");
        }
        Unavailable();
    }

    private void Unavailable() => Toast.MakeText(context, "This launcher action is unavailable.", ToastLength.Short)?.Show();
}
