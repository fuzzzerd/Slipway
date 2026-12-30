using Android.App.Usage;
using Slipway.Models;

namespace Slipway.Services.Device;

internal sealed class DailyActivity(UsageStatsManager usage, Permissions permissions)
{
    private bool active;
    private bool reading;
    private DayWindow? pending;
    private long? midnight;
    internal DailyActivityTotals Totals { get; private set; }
    internal event Action? Changed;

    internal void SetActive(bool enabled)
    {
        if (active == enabled)
        {
            return;
        }

        active = enabled;
        if (active)
        {
            Refresh(TimeChange.ClockReset);
        }
        else
        {
            pending = null;
            Publish(default);
        }
    }

    internal async void Refresh(TimeChange change)
    {
        if (!active || change == TimeChange.LocaleChanged)
        {
            return;
        }

        var today = Today();
        if (change == TimeChange.ClockReset || midnight != today.Midnight)
        {
            midnight = today.Midnight;
            Publish(default);
        }

        // Let one Android query finish. Only the latest requested window matters.
        pending = today;
        if (reading)
        {
            return;
        }

        reading = true;
        while (pending is { } window)
        {
            pending = null;
            var totals = await Task.Run(() => Read(window));
            permissions.Refresh();
            if (active && pending is null && Today().Midnight == window.Midnight)
            {
                Publish(totals);
            }
        }
        reading = false;
    }

    private void Publish(DailyActivityTotals totals)
    {
        if (totals != Totals)
        {
            Totals = totals;
            Changed?.Invoke();
        }
    }

    private readonly record struct DayWindow(long Midnight, long Now, long HistoryStart);

    private static DayWindow Today()
    {
        // Calendar days keep midnight aligned across daylight saving changes.
        using var calendar = Java.Util.Calendar.Instance!;
        var now = calendar.TimeInMillis;
        calendar.Set(Java.Util.CalendarField.HourOfDay, 0);
        calendar.Set(Java.Util.CalendarField.Minute, 0);
        calendar.Set(Java.Util.CalendarField.Second, 0);
        calendar.Set(Java.Util.CalendarField.Millisecond, 0);
        var midnight = calendar.TimeInMillis;
        calendar.Add(Java.Util.CalendarField.Date, -2);
        return new(midnight, now, calendar.TimeInMillis);
    }

    private DailyActivityTotals Read(DayWindow window)
    {
        // Android can reject the query after access is revoked or before the first unlock.
        try
        {
            using var events = usage.QueryEvents(window.HistoryStart, window.Now + 1);
            using var entry = new UsageEvents.Event();
            // Even an unrelated first event establishes history before midnight.
            if (events is null || !events.GetNextEvent(entry) || entry.TimeStamp >= window.Midnight)
            {
                return default;
            }

            return DailyActivityTotals.Measure(ReadChanges(events, entry), window.Midnight, window.Now);
        }
        catch (Exception error) when (error is Java.Lang.SecurityException or Java.Lang.IllegalStateException)
        {
            return default;
        }
    }

    private static IEnumerable<DeviceActivityEvent> ReadChanges(UsageEvents events, UsageEvents.Event entry)
    {
        do
        {
            DeviceActivityChange? change = entry.EventType switch
            {
                UsageEventType.ScreenInteractive => DeviceActivityChange.ScreenOn,
                UsageEventType.ScreenNonInteractive => DeviceActivityChange.ScreenOff,
                UsageEventType.KeyguardShown => DeviceActivityChange.Locked,
                UsageEventType.KeyguardHidden => DeviceActivityChange.Unlocked,
                UsageEventType.DeviceStartup => DeviceActivityChange.Startup,
                UsageEventType.DeviceShutdown => DeviceActivityChange.Shutdown,
                _ => null
            };
            if (change is { } activity)
            {
                yield return new(entry.TimeStamp, activity);
            }
        }
        while (events.GetNextEvent(entry));
    }
}
