namespace Slipway.Models;

internal enum DeviceActivityChange { ScreenOn, ScreenOff, Locked, Unlocked, Shutdown, Startup }
internal readonly record struct DeviceActivityEvent(long Timestamp, DeviceActivityChange Change);

internal readonly record struct DailyActivityTotals(int? Unlocks, long? ScreenMilliseconds)
{
    // The Android query supplies events in chronological order, including events before midnight.
    internal static DailyActivityTotals Measure(IEnumerable<DeviceActivityEvent> events, long midnight, long now)
    {
        bool? screenOn = null;
        bool? locked = null;
        var screenTimeKnown = true;
        var cursor = midnight;
        var unlocks = 0;
        var screenTime = 0L;

        foreach (var change in events)
        {
            if (change.Timestamp > now)
            {
                break;
            }

            AccumulateUntil(change.Timestamp);
            switch (change.Change)
            {
                case DeviceActivityChange.ScreenOn: screenOn = true; break;
                case DeviceActivityChange.ScreenOff: screenOn = false; break;
                case DeviceActivityChange.Locked: locked = true; break;
                case DeviceActivityChange.Unlocked:
                    locked = false;
                    if (change.Timestamp >= midnight)
                    {
                        unlocks++;
                    }
                    break;
                case DeviceActivityChange.Shutdown: (screenOn, locked) = (false, null); break;
                case DeviceActivityChange.Startup: (screenOn, locked) = (null, null); break;
            }
        }

        AccumulateUntil(now);
        return new(unlocks, screenTimeKnown ? screenTime : null);

        void AccumulateUntil(long end)
        {
            if (end <= cursor)
            {
                return;
            }

            if (screenOn == true && locked == false)
            {
                screenTime += end - cursor;
            }
            else if (screenOn != false && locked != true)
            {
                // An interval that could have been on and unlocked makes the estimate incomplete.
                screenTimeKnown = false;
            }

            cursor = end;
        }
    }
}
