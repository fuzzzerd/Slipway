using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Avalonia.Controls;
using Slipway.ViewModels;
using Slipway.Views;

namespace Slipway.Platform;

// Keep the component registered by earlier builds when the managed namespace changes.
[Activity(
    Name = "crc641faaffec933aab4c.HomeActivity",
    Exported = true,
    LaunchMode = Android.Content.PM.LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.UiMode,
    EnableOnBackInvokedCallback = true,
    Theme = "@style/SlipwayTheme"
)]
[IntentFilter([Intent.ActionMain], Categories = [Intent.CategoryHome, Intent.CategoryDefault])]
[IntentFilter([Intent.ActionMain], Categories = [Intent.CategoryLauncher])]
public sealed class HomeActivity : LauncherActivity
{
    private HomeViewModel Model => App.Home;
    private HomeView Home => (HomeView)Root;
    private protected override void Back() => Model.BackCommand.Execute(null);

    private protected override UserControl CreateView(Bundle? savedInstanceState)
    {
        if (savedInstanceState is null && Intent?.HasCategory(Intent.CategoryHome) == true)
        {
            Model.HomeCommand.Execute(null);
        }
        return new HomeView { DataContext = Model };
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // Set this after Avalonia installs its surface so Home receives touch input.
        SetTranslucent(false);
    }

    private protected override void Activate(object token)
    {
        Model.Resume(token, Resources!.Configuration!.ScreenWidthDp);
        Model.PaletteChanged += ApplyTheme;
        Model.OpenSettings += OpenSettings;
        Model.OpenWellbeing += OpenWellbeing;
        Home.SwipeDown += ExpandNotifications;
        Home.SwipeUp += OpenAppList;
        Home.Tick += Tick;
    }

    private protected override void Deactivate()
    {
        Home.CancelGesture();
        Home.SwipeDown -= ExpandNotifications;
        Home.SwipeUp -= OpenAppList;
        Home.Tick -= Tick;
        Model.PaletteChanged -= ApplyTheme;
        Model.OpenSettings -= OpenSettings;
        Model.OpenWellbeing -= OpenWellbeing;
    }

    private void OpenSettings() => StartActivity(typeof(SettingsActivity));

    private void OpenWellbeing()
    {
        using var system = new Intent("android.settings.WELLBEING_SETTINGS");
        using var google = new Intent("com.google.android.apps.wellbeing.action.HOME").SetPackage("com.google.android.apps.wellbeing");
        if (!TryOpen(system) && !TryOpen(google))
        {
            Toast.MakeText(this, "Android could not open Wellbeing.", ToastLength.Short)?.Show();
        }
    }

    private protected override void ApplyTheme()
    {
        var palette = Model.Palette;
        var window = Window!;
        if (palette.Wallpaper)
        {
            window.AddFlags(WindowManagerFlags.ShowWallpaper);
            window.SetBackgroundDrawableResource(Android.Resource.Color.Transparent);
        }
        else
        {
            window.ClearFlags(WindowManagerFlags.ShowWallpaper);
            window.SetBackgroundDrawable(new ColorDrawable(new Android.Graphics.Color((int)palette.Canvas)));
        }
        SetLightBars(palette.Wallpaper ? palette.DarkInk : !palette.Dark);
    }

    private void ExpandNotifications()
    {
        if (!Model.Settings.SwipeDownForNotifications)
        {
            return;
        }

        try
        {
            // Android grants EXPAND_STATUS_BAR but does not expose the method in the public SDK.
            if (GetSystemService("statusbar") is { } statusBar)
            {
                using var type = statusBar.Class;
                using var expand = type.GetMethod("expandNotificationsPanel");
                expand?.Invoke(statusBar);
            }
        }
        catch (Java.Lang.Exception error) when (error is Java.Lang.ReflectiveOperationException or Java.Lang.SecurityException)
        {
            Android.Util.Log.Warn(nameof(HomeActivity), $"Android could not open the notification shade: {error.Message}");
        }
    }

    private void OpenAppList()
    {
        if (Model.Settings.SwipeUpForAppList)
        {
            Model.OpenAppListCommand.Execute(null);
        }
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent is { Action: Intent.ActionMain } && intent.HasCategory(Intent.CategoryHome))
        {
            Model.HomeCommand.Execute(null);
        }
    }
}
