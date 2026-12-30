using System.Collections.Immutable;
using Slipway.Models;
using Slipway.Platform;

namespace Slipway.Services.Device;

internal sealed class NotificationBadges(Permissions permissions)
{
    private NotificationListener? connected;

    private bool active;
    internal event Action? BadgesChanged;

    internal void SetActive(bool enabled)
    {
        if (active == enabled)
        {
            return;
        }

        active = enabled;
        RefreshBadges();
    }

    internal IReadOnlySet<LauncherAppIdentity> Badges { get; private set; } = ImmutableHashSet<LauncherAppIdentity>.Empty;

    private void RefreshBadges()
    {
        var next = active && connected is { } listener
            ? listener.ReadBadgeApps() : ImmutableHashSet<LauncherAppIdentity>.Empty;
        if (Badges.SetEquals(next))
        {
            return;
        }

        Badges = next;
        BadgesChanged?.Invoke();
    }

    internal void Connect(NotificationListener listener)
    {
        connected = listener;
        permissions.RefreshNotificationAccess();
        RefreshBadges();
    }

    internal void Disconnect(NotificationListener listener)
    {
        // A retiring service must not detach its replacement.
        if (connected != listener)
        {
            return;
        }

        connected = null;
        permissions.RefreshNotificationAccess();
        RefreshBadges();
    }

    internal bool IsObserved(NotificationListener listener) => active && connected == listener;

    internal void NotifyChanged(NotificationListener listener)
    {
        if (IsObserved(listener))
        {
            permissions.RefreshNotificationAccess();
            RefreshBadges();
        }
    }
}
