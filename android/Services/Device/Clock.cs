using Android.Content;
using Android.Content.PM;
using Android.Provider;
using Android.Text.Format;
using Slipway.Models;

namespace Slipway.Services.Device;

internal enum TimeChange { Tick, ClockReset, LocaleChanged }

internal sealed class Clock(Context context, PackageManager packages) : BroadcastReceiver
{
    private bool listening;
    internal event Action<TimeChange>? Changed;

    internal void SetActive(bool active)
    {
        if (active == listening)
        {
            return;
        }

        listening = active;
        if (!active)
        {
            context.UnregisterReceiver(this);
            return;
        }

        using var filter = new IntentFilter(Intent.ActionTimeTick);
        filter.AddAction(Intent.ActionTimeChanged);
        filter.AddAction(Intent.ActionTimezoneChanged);
        filter.AddAction(Intent.ActionDateChanged);
        filter.AddAction(Intent.ActionLocaleChanged);
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            context.RegisterReceiver(this, filter, ReceiverFlags.NotExported);
        }
        else
        {
            context.RegisterReceiver(this, filter);
        }
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (!listening)
        {
            return;
        }

        var change = intent?.Action switch
        {
            Intent.ActionTimeChanged or Intent.ActionTimezoneChanged => TimeChange.ClockReset,
            Intent.ActionLocaleChanged => TimeChange.LocaleChanged,
            _ => TimeChange.Tick
        };
        Changed?.Invoke(change);
    }

    internal string? FindDefaultAppPackage()
    {
        using var intent = new Intent(AlarmClock.ActionShowAlarms);
        using var resolved = packages.ResolveActivity(intent, PackageInfoFlags.MatchDefaultOnly);
        if (resolved?.ActivityInfo is not { PackageName: { } packageName, Name: { } activityName })
        {
            return null;
        }

        // Android can return its chooser when no default app is set.
        var handlers = packages.QueryIntentActivities(intent, PackageInfoFlags.MatchDefaultOnly);
        return handlers?.Any(handler => handler.ActivityInfo is { } activity &&
            activity.PackageName == packageName && activity.Name == activityName) == true ? packageName : null;
    }

    internal string Format(ClockDisplay display)
    {
        using var now = new Java.Util.Date();
        return display switch
        {
            ClockDisplay.DateOnly => Date(),
            ClockDisplay.TimeOnly => Time(),
            ClockDisplay.DateAndTime => $"{Date()} · {Time()}",
            _ => throw new InvalidOperationException($"Unknown clock display: {display}")
        };

        string Date()
        {
            using var formatter = DateFormat.GetMediumDateFormat(context)!;
            return formatter.Format(now)!;
        }

        string Time()
        {
            using var formatter = DateFormat.GetTimeFormat(context)!;
            return formatter.Format(now)!;
        }
    }
}
