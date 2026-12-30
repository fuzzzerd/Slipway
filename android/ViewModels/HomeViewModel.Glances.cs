using CommunityToolkit.Mvvm.Input;
using Slipway.Models;
using Slipway.Services.Device;

namespace Slipway.ViewModels;

internal sealed partial class HomeViewModel
{
    internal event Action? OpenWellbeing;
    public MediaPlayback Playback => android.Playback;
    public string ClockText => android.Clock.Format(Settings.ClockDisplay);
    public double ClockSize => Settings.ClockDisplay == ClockDisplay.DateAndTime
        ? Math.Clamp((widthDp - 24) * .055, 18, 32) : 32;
    public string Unlocks => android.Activity.Totals.Unlocks?.ToString() ?? "Unavailable";
    public string ScreenTime => (android.Activity.Totals.ScreenMilliseconds / 60_000) switch
    {
        null => "Unavailable",
        >= 60 and var minutes => $"{minutes / 60} h {minutes % 60} min",
        var minutes => $"{minutes} min"
    };

    private bool CanUseGlances => CanUseList && State.IsHome;

    [RelayCommand] private void InvokeControl(NowPlayingControl control)
    {
        if (CanUseGlances)
        {
            Playback.InvokeControl(control);
        }
    }

    [RelayCommand] private void OpenClock()
    {
        if (!CanUseGlances || !Settings.ShowClock)
        {
            return;
        }

        if (Settings.ClockAppId.Length > 0)
        {
            catalog.LaunchApp(Settings.ClockAppId);
        }
        else if (android.Clock.FindDefaultAppPackage() is { } package)
        {
            catalog.LaunchCurrentProfileApp(package);
        }
    }

    [RelayCommand] private void OpenActivity()
    {
        if (!CanUseGlances || !Settings.ShowDailyActivity)
        {
            return;
        }

        if (Settings.WellbeingAppId.Length > 0)
        {
            catalog.LaunchApp(Settings.WellbeingAppId);
        }
        else
        {
            OpenWellbeing?.Invoke();
        }
    }

    [RelayCommand] private void OpenPlayer()
    {
        if (CanUseGlances && Playback.Current?.Player is { } player)
        {
            catalog.LaunchPackage(player.PackageName, player.ProfileSerial);
        }
    }
}
