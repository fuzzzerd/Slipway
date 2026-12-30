using Android.App;
using Android.Content;

namespace Slipway.Services.Device;

internal sealed class Wallpaper(Context context) : Java.Lang.Object, WallpaperManager.IOnColorsChangedListener
{
    private WallpaperManager? manager;
    internal bool SystemDark { get; private set; } = context.Resources!.Configuration!.IsNightModeActive;
    internal bool DarkInk { get; private set; }
    internal event Action? Changed;

    internal void RefreshTheme()
    {
        var dark = context.Resources!.Configuration!.IsNightModeActive;
        if (SystemDark == dark)
        {
            return;
        }

        SystemDark = dark;
        Changed?.Invoke();
    }

    internal void SetActive(bool active)
    {
        if (!active)
        {
            StopListening();
            return;
        }
        // Android 11 has no public dark-text hint. Use light ink without a hint.
        if (manager is not null || !OperatingSystem.IsAndroidVersionAtLeast(31) ||
            WallpaperManager.GetInstance(context) is not { } wallpaper)
        {
            return;
        }

        try
        {
            wallpaper.AddOnColorsChangedListener(this, null);
            manager = wallpaper;
            UpdateInk(wallpaper.GetWallpaperColors((int)WallpaperManagerFlags.System));
        }
        catch (Java.Lang.SecurityException)
        {
            StopListening();
            UpdateInk(null);
        }
    }

    public void OnColorsChanged(WallpaperColors? colors, int which)
    {
        if (manager is not null && (which & (int)WallpaperManagerFlags.System) != 0)
        {
            UpdateInk(colors);
        }
    }

    private void UpdateInk(WallpaperColors? colors)
    {
        var next = OperatingSystem.IsAndroidVersionAtLeast(31) && colors is not null &&
            (colors.ColorHints & (int)WallpaperColorsHint.SupportsDarkText) != 0;
        if (next == DarkInk)
        {
            return;
        }

        DarkInk = next;
        Changed?.Invoke();
    }

    private void StopListening()
    {
        manager?.RemoveOnColorsChangedListener(this);
        manager = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopListening();
        }

        base.Dispose(disposing);
    }
}
