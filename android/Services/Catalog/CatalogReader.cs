using System.Collections.Immutable;
using Android.Content.PM;
using Android.OS;
using Slipway.Models;

namespace Slipway.Services.Catalog;

internal sealed class CatalogReader(LauncherApps apps, UserManager users)
{
    internal long CurrentProfileSerial { get; } = users.GetSerialNumberForUser(Process.MyUserHandle());

    internal UserHandle? Profile(LauncherAppIdentity app) => users.GetUserForSerialNumber(app.ProfileSerial);

    internal LauncherEntries Scan()
    {
        var entries = new List<LauncherEntry>();
        foreach (var profile in apps.Profiles ?? throw new InvalidOperationException("Android returned no profile list."))
        {
            var serial = users.GetSerialNumberForUser(profile);
            if (serial < 0)
            {
                continue;
            }

            var kind = GetProfileKind(profile);
            var menus = new Dictionary<AppTarget, List<AppShortcut>>();
            foreach (var shortcut in Query(profile))
            {
                using var info = shortcut;
                if (!info.IsEnabled || info.Package is not { } package || info.Id is not { } id)
                {
                    continue;
                }

                if (info.IsPinned)
                {
                    entries.Add(new(info.ShortLabel, kind, new ShortcutTarget(new(serial, package), id)));
                }
                if (MenuTarget(info, serial) is { } target)
                {
                    if (!menus.TryGetValue(target, out var choices))
                    {
                        menus[target] = choices = [];
                    }
                    choices.Add(new(id, info.ShortLabel ?? id, info.IsPinned));
                }
            }

            var activities = apps.GetActivityList(null, profile) ?? throw new InvalidOperationException("Android returned no activity list.");
            foreach (var activity in activities)
            {
                using var info = activity;
                using var component = info.ComponentName;
                // Android can synthesize an entry that opens App info instead of the app.
                if (component?.PackageName is not { } package || component.ClassName is not { } name ||
                    name == "android.app.AppDetailsActivity")
                {
                    continue;
                }

                var target = new AppTarget(new(serial, package), name);
                var shortcuts = menus.GetValueOrDefault(target)?.OrderBy(item => item.Id, StringComparer.Ordinal);
                entries.Add(new(info.Label, kind, target, shortcuts?.ToImmutableArray() ?? []));
            }
        }
        return new LauncherEntries(entries.DistinctBy(entry => entry.Id));
    }

    // Pinned-only shortcuts are entries, not actions on the publisher's menu.
    private static AppTarget? MenuTarget(ShortcutInfo shortcut, long profileSerial)
    {
        if (!shortcut.IsDynamic && !shortcut.IsDeclaredInManifest)
        {
            return null;
        }

        using var activity = shortcut.Activity;
        return activity?.PackageName is { } package && package == shortcut.Package && activity.ClassName is { } name
            ? new AppTarget(new(profileSerial, package), name) : null;
    }

    internal HashSet<string>? ReadPinsForMenuShortcut(UserHandle profile, AppTarget publisher, string id)
    {
        // Android replaces all pins, including disabled ones. Recheck the publishing activity.
        var pinned = new HashSet<string>(StringComparer.Ordinal);
        var available = false;
        foreach (var shortcut in Query(profile, publisher.App.PackageName))
        {
            using var info = shortcut;
            if (info.IsPinned && info.Id is { } pinnedId)
            {
                pinned.Add(pinnedId);
            }
            if (info.Id == id && info.IsEnabled && MenuTarget(info, publisher.App.ProfileSerial) == publisher)
            {
                available = true;
            }
        }
        return available ? pinned : null;
    }

    internal ShortcutInfo? FindPinned(UserHandle profile, ShortcutTarget shortcut) =>
        Query(profile, shortcut.App.PackageName, shortcut.ShortcutId).SingleOrDefault();

    private IList<ShortcutInfo> Query(UserHandle profile, string? packageName = null, string? pinnedId = null)
    {
        if (!apps.HasShortcutHostPermission || users.IsQuietModeEnabled(profile))
        {
            return [];
        }

        using var query = new LauncherApps.ShortcutQuery();
        if (packageName is not null)
        {
            query.SetPackage(packageName);
        }
        var flags = LauncherAppsShortcutQueryFlags.MatchPinned;
        if (pinnedId is null)
        {
            flags |= LauncherAppsShortcutQueryFlags.MatchManifest | LauncherAppsShortcutQueryFlags.MatchDynamic;
        }
        else
        {
            query.SetShortcutIds([pinnedId]);
        }
        query.SetQueryFlags(flags);
        return apps.GetShortcuts(query, profile) ?? throw new InvalidOperationException("Android returned no shortcut list.");
    }

    private LauncherProfileKind GetProfileKind(UserHandle profile)
    {
        if (profile.Equals(Process.MyUserHandle()))
        {
            if (users.IsManagedProfile)
            {
                return LauncherProfileKind.Work;
            }
            return OperatingSystem.IsAndroidVersionAtLeast(33) && users.IsProfile
                ? LauncherProfileKind.Other : LauncherProfileKind.Personal;
        }

        if (OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            using var info = apps.GetLauncherUserInfo(profile);
            if (info?.UserType == UserManager.UserTypeProfileManaged)
            {
                return LauncherProfileKind.Work;
            }
        }
        return LauncherProfileKind.Other;
    }
}
