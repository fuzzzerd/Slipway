using Android.App;
using Android.Content;
using Slipway.Platform;

namespace Slipway.Services.Device;

internal sealed class Permissions(Context context, AppOpsManager appOps, NotificationManager manager)
{
    internal event Action? Changed;
    internal bool UsageGranted { get; private set; }
    internal bool NotificationsGranted { get; private set; }

    internal ComponentName CreateListenerComponent() =>
        new(context.PackageName!, NotificationListener.ComponentClassName);

    private bool HasUsageAccess()
    {
        var uid = Android.OS.Process.MyUid();
        var op = AppOpsManager.OpstrGetUsageStats;
#pragma warning disable CA1422 // Android 11–15 use the older AppOps binding.
        var mode = OperatingSystem.IsAndroidVersionAtLeast(36)
            ? appOps.CheckOpNoThrow(op, uid, context.PackageName!)
            : appOps.UnsafeCheckOpNoThrow(op, uid, context.PackageName!);
#pragma warning restore CA1422
        return mode == AppOpsManagerMode.Allowed;
    }

    internal void Refresh() => RefreshAccess(HasUsageAccess());
    internal void RefreshNotificationAccess() => RefreshAccess(UsageGranted);

    private void RefreshAccess(bool usage)
    {
        using var component = CreateListenerComponent();
        var notifications = manager.IsNotificationListenerAccessGranted(component);
        if (usage == UsageGranted && notifications == NotificationsGranted)
        {
            return;
        }

        UsageGranted = usage;
        NotificationsGranted = notifications;
        Changed?.Invoke();
    }
}
