namespace Slipway.Models;

internal enum ThemeChoice { System, Light, Dark }
internal enum ClockDisplay { DateAndTime, DateOnly, TimeOnly }
internal enum HapticEffect { Tick, LowTick, Click, Thud, Custom, System }
internal enum AppLabelSize { XS = -2, Small = -1, Medium = 0, Large = 1, XL = 2 }

internal sealed record HapticOption(HapticEffect Kind, int DurationMs = 0)
{
    public bool CustomPulse => Kind == HapticEffect.Custom;

    public override string ToString() => Kind switch
    {
        HapticEffect.LowTick => $"Low Tick — {DurationMs} ms",
        HapticEffect.Custom or HapticEffect.System => Kind.ToString(),
        _ => $"{Kind} — {DurationMs} ms"
    };
}
