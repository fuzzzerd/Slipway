using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Slipway.Services;

namespace Slipway.ViewModels;

internal sealed partial class HomeViewModel : ObservableObject
{
    private readonly LauncherCatalog catalog;
    private readonly AndroidSystemService android;
    private object? host;
    private int widthDp;
    internal bool IsActive => host is not null;
    public LauncherSettings Settings { get; }
    internal event Action? PaletteChanged;
    internal event Action? OpenSettings;
    [ObservableProperty] public partial HomePalette Palette { get; private set; }
    public bool NeedsUsage => Settings.ShowDailyActivity && !android.Permissions.UsageGranted;

    internal HomeViewModel(LauncherCatalog catalog, LauncherSettings settings, AndroidSystemService android)
    {
        this.catalog = catalog;
        Settings = settings;
        this.android = android;
        Palette = new(android.IsDark, Settings.ShowWallpaper, android.Wallpaper.DarkInk);
        RefreshEntries();

        // Home retains its navigation state across Activity recreation and trips to Settings.
        catalog.Changed += CatalogChanged;
        settings.PropertyChanged += SettingsChanged;
        android.Wallpaper.Changed += ApplyAppearance;
        android.Permissions.Changed += () => OnPropertyChanged(nameof(NeedsUsage));
        android.Notifications.BadgesChanged += UpdateDots;
        android.Clock.Changed += _ => OnPropertyChanged(nameof(ClockText));
        android.Activity.Changed += () =>
        {
            OnPropertyChanged(nameof(Unlocks));
            OnPropertyChanged(nameof(ScreenTime));
        };
    }

    internal void Resume(object token, int width)
    {
        host = token;
        widthDp = width;
        RefreshClock();
    }

    internal bool Pause(object token)
    {
        if (host != token)
        {
            return false;
        }
        host = null;
        return true;
    }

    private void RefreshClock()
    {
        OnPropertyChanged(nameof(ClockSize));
        OnPropertyChanged(nameof(ClockText));
    }

    private void ApplyAppearance()
    {
        Palette = new(android.IsDark, Settings.ShowWallpaper, android.Wallpaper.DarkInk);
        PaletteChanged?.Invoke();
    }

    private void SettingsChanged(object? sender, PropertyChangedEventArgs change)
    {
        switch (change.PropertyName)
        {
            case nameof(Settings.ClockDisplay):
                RefreshClock();
                break;
            case nameof(Settings.Theme) or nameof(Settings.ShowWallpaper):
                ApplyAppearance();
                break;
            case nameof(Settings.FavoriteEntryIds) or nameof(Settings.SeparateWorkApps) or nameof(Settings.SuppressFavoriteInstructions)
                or nameof(Settings.LabelSize)
                or nameof(Settings.ShowHomeIcons) or nameof(Settings.ShowListIcons) or nameof(Settings.IconPack) or nameof(Settings.IconSizeDp):
                RefreshEntries();
                break;
            case nameof(Settings.ShowDailyActivity):
                OnPropertyChanged(nameof(NeedsUsage));
                break;
        }
    }
}
