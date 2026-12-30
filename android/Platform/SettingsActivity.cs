using System.ComponentModel;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Avalonia.Controls;
using Avalonia.Styling;
using Slipway.Services;
using Slipway.ViewModels;
using Slipway.Views;
using AndroidSettings = Android.Provider.Settings;

namespace Slipway.Platform;

[Activity(Name = "crc6467585dffa3a44d8f.SettingsActivity", Label = "Settings", Exported = false,
    Theme = "@style/SlipwayTheme", ConfigurationChanges = ConfigChanges.UiMode,
    EnableOnBackInvokedCallback = true)]
public sealed class SettingsActivity : LauncherActivity
{
    private SettingsViewModel model = null!;
    private protected override void Back() => model.BackCommand.Execute(null);

    private protected override UserControl CreateView(Bundle? savedInstanceState)
    {
        model = new(App.Catalog, App.Settings, App.AndroidSystem, savedInstanceState?.GetBoolean(nameof(model.Reordering)) == true);
        ApplyTheme();
        return new SettingsView();
    }

    private protected override void Activate(object token)
    {
        App.ResumeSettings(token);
        model.Resume();
        Root.DataContext = model;
        model.CloseSettings += Finish;
        App.AndroidSystem.Wallpaper.Changed += ApplyTheme;
        App.Settings.PropertyChanged += OnSettingChanged;
    }

    private protected override void Deactivate()
    {
        App.Settings.PropertyChanged -= OnSettingChanged;
        App.AndroidSystem.Wallpaper.Changed -= ApplyTheme;
        model.CloseSettings -= Finish;
        model.Pause();
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        outState.PutBoolean(nameof(model.Reordering), model.Reordering);
        base.OnSaveInstanceState(outState);
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs change)
    {
        var settings = App.Settings;
        switch (change.PropertyName)
        {
            case nameof(LauncherSettings.Theme):
                ApplyTheme();
                break;
            case nameof(LauncherSettings.HapticStrength) or nameof(LauncherSettings.HapticDurationMs) or nameof(LauncherSettings.SelectedEffect):
                Tick();
                break;
            case nameof(LauncherSettings.ShowDailyActivity) when settings.ShowDailyActivity:
                App.Permissions.Refresh();
                if (!App.Permissions.UsageGranted)
                {
                    using var usage = new Intent(AndroidSettings.ActionUsageAccessSettings);
                    if (!TryOpen(usage))
                    {
                        ShowError("Could not open Android Usage Access settings.");
                    }
                }
                break;
            case nameof(LauncherSettings.NotificationDotsEnabled) when settings.NotificationDotsEnabled:
            case nameof(LauncherSettings.NowPlayingEnabled) when settings.NowPlayingEnabled:
                App.Permissions.RefreshNotificationAccess();
                if (!App.Permissions.NotificationsGranted)
                {
                    OpenNotificationAccess();
                }
                break;
        }
    }

    private void OpenNotificationAccess()
    {
        using var component = App.Permissions.CreateListenerComponent();
        using var detail = new Intent(AndroidSettings.ActionNotificationListenerDetailSettings);
        using var list = new Intent(AndroidSettings.ActionNotificationListenerSettings);
        detail.PutExtra(AndroidSettings.ExtraNotificationListenerComponentName, component.FlattenToString());
        if (!TryOpen(detail) && !TryOpen(list))
        {
            ShowError("Could not open Android notification access settings.");
        }
    }

    private void ShowError(string message)
    {
        using var builder = new AlertDialog.Builder(this);
        builder.SetMessage(message);
        builder.SetPositiveButton(Android.Resource.String.Ok, (_, _) => { });
        builder.Show();
    }

    private protected override void ApplyTheme()
    {
        var dark = App.AndroidSystem.IsDark;
        Avalonia.Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        SetLightBars(!dark);
    }
}
