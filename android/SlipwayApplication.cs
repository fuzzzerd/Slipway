using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Avalonia.Android;
using Slipway.Services;
using Slipway.Services.Device;
using Slipway.ViewModels;

namespace Slipway;

[Application]
public sealed class SlipwayApplication : AvaloniaAndroidApplication<SlipwayApp>
{
    public SlipwayApplication(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership) { }

    // The notification listener can connect before either activity exists.
    internal LauncherApps Apps => field ??= Require<LauncherApps>(LauncherAppsService);
    internal UserManager Users => field ??= Require<UserManager>(UserService);
    internal Permissions Permissions => field ??= new(this, Require<AppOpsManager>(AppOpsService), Require<NotificationManager>(NotificationService));
    internal NotificationBadges Notifications => field ??= new(Permissions);
    internal Launcher Launcher => field ??= new(this);

    internal T Require<T>(string name) where T : Java.Lang.Object =>
        GetSystemService(name) as T ?? throw new InvalidOperationException($"Android service '{name}' is unavailable.");
}

internal sealed class Launcher
{
    internal LauncherCatalog Catalog { get; }
    internal LauncherSettings Settings { get; }
    internal AndroidSystemService AndroidSystem { get; }
    internal HomeViewModel Home { get; }
    internal Permissions Permissions => AndroidSystem.Permissions;
    private object? settingsHost;

    internal Launcher(SlipwayApplication app)
    {
        var packages = app.PackageManager ?? throw new InvalidOperationException("Package manager is unavailable.");
        var preferences = app.GetSharedPreferences("preferences", FileCreationMode.Private)
            ?? throw new InvalidOperationException("Launcher preferences are unavailable.");
        Catalog = new(app, app.Apps, new(app.Apps, app.Users), packages);
        Settings = new(preferences, Catalog);
        AndroidSystem = new(app, app.Users, packages, Settings);
        Home = new(Catalog, Settings, AndroidSystem);
        AndroidSystem.Clock.Changed += AndroidSystem.Activity.Refresh;
        Permissions.Changed += UpdateObservers;
        Settings.PropertyChanged += (_, _) => UpdateObservers();
    }

    // A late pause from a replaced Activity must not stop its replacement's observers.
    internal void ResumeSettings(object token) => settingsHost = token;

    internal void Pause(object token)
    {
        if (settingsHost == token)
        {
            settingsHost = null;
        }
        else if (!Home.Pause(token))
        {
            return;
        }
        UpdateVisibility();
    }

    private bool Visible => Home.IsActive || settingsHost is not null;

    internal void UpdateVisibility()
    {
        if (Visible)
        {
            Permissions.Refresh();
            AndroidSystem.Wallpaper.RefreshTheme();
        }
        UpdateObservers();
        Catalog.SetActive(Visible);
    }

    private void UpdateObservers() => AndroidSystem.UpdateObservers(Home.IsActive, Visible);

    internal void ConfigurationChanged()
    {
        AndroidSystem.Wallpaper.RefreshTheme();
        if (Visible)
        {
            Catalog.RequestRefresh();
        }
    }
}
