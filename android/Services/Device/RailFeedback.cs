using Android.Content;
using Android.Media;
using Android.OS;
using Android.Views;
using Slipway.Models;
using Primitive = Android.OS.VibrationEffectCompositionPrimitive;

namespace Slipway.Services.Device;

internal sealed class RailFeedback
{
    private readonly Vibrator? vibrator;
    private readonly VibrationAttributes? touch;
    private readonly AudioAttributes? sonification;
    private readonly Dictionary<HapticEffect, int> primitives = [];
    private VibrationEffect? effect;
    private (HapticEffect Effect, int Strength, int DurationMs) lastPulse;
    internal IReadOnlyList<HapticOption> Effects { get; }

    internal RailFeedback(Context context)
    {
        vibrator = OperatingSystem.IsAndroidVersionAtLeast(31)
            ? (context.GetSystemService(Context.VibratorManagerService) as VibratorManager)?.DefaultVibrator
            : context.GetSystemService(Context.VibratorService) as Vibrator;
        var options = new List<HapticOption>();
        if (OperatingSystem.IsAndroidVersionAtLeast(31) && vibrator is not null)
        {
            AddPrimitive(HapticEffect.Tick, Primitive.Tick);
            AddPrimitive(HapticEffect.LowTick, Primitive.LowTick);
            AddPrimitive(HapticEffect.Click, Primitive.Click);
            AddPrimitive(HapticEffect.Thud, Primitive.Thud);

            void AddPrimitive(HapticEffect kind, Primitive primitive)
            {
                if (vibrator.GetPrimitiveDurations((int)primitive) is not [> 0 and var duration])
                {
                    return;
                }

                primitives.Add(kind, (int)primitive);
                options.Add(new(kind, duration));
            }
        }
        if (vibrator?.HasAmplitudeControl == true)
        {
            options.Add(new(HapticEffect.Custom));
        }

        if (options.Count == 0)
        {
            options.Add(new(HapticEffect.System));
        }

        Effects = options;

        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            touch = VibrationAttributes.CreateForUsage((int)VibrationAttributesUsageType.Touch);
        }
        else
        {
            sonification = new AudioAttributes.Builder()!.SetUsage(AudioUsageKind.AssistanceSonification)!
                .SetContentType(AudioContentType.Sonification)!.Build();
        }
    }

    // A restored preference may refer to an effect this device does not support.
    internal HapticOption Resolve(HapticEffect selected)
    {
        for (var i = 0; i < Effects.Count; i++)
        {
            if (Effects[i].Kind == selected)
            {
                return Effects[i];
            }
        }

        return Effects[0];
    }

    internal void Tick(View view, LauncherSettings settings)
    {
        var strength = settings.HapticStrength;
        if (strength == 0 || !view.HapticFeedbackEnabled)
        {
            return;
        }

        var kind = Resolve(settings.SelectedEffect).Kind;
        if (kind == HapticEffect.System)
        {
            var firm = strength > 50;
            view.PerformHapticFeedback(OperatingSystem.IsAndroidVersionAtLeast(34)
                ? (firm ? FeedbackConstants.SegmentTick : FeedbackConstants.SegmentFrequentTick)
                : (firm ? FeedbackConstants.VirtualKey : FeedbackConstants.ClockTick));
            return;
        }

        var duration = settings.HapticDurationMs;
        if (effect is null || lastPulse != (kind, strength, duration))
        {
            effect?.Dispose();
            effect = kind == HapticEffect.Custom
                ? VibrationEffect.CreateOneShot(duration, (strength * 255 + 50) / 100)
                : VibrationEffect.StartComposition()!.AddPrimitive(primitives[kind], strength / 100f)!.Compose();
            lastPulse = (kind, strength, duration);
        }
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            vibrator!.Vibrate(effect!, touch!);
        }
        else if (Android.Provider.Settings.System.GetInt(view.Context!.ContentResolver, Android.Provider.Settings.System.HapticFeedbackEnabled, 1) != 0)
        {
            vibrator!.Vibrate(effect!, sonification!);
        }
    }
}
