using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Slipway.Models;
using Slipway.Services;

namespace Slipway.ViewModels;

internal sealed record Option(string Id, string Label)
{
    public override string ToString() => Label;
}

internal sealed class FavoriteRow(LauncherEntry entry, RowStyle style, LauncherCatalog? icons) : EntryRowModel(entry, style, icons)
{
    public IRelayCommand? Up { get; internal set; }
    public IRelayCommand? Down { get; internal set; }
}

internal sealed partial class SettingsViewModel(LauncherCatalog catalog, LauncherSettings settings, AndroidSystemService android,
    bool reordering) : ObservableObject
{
    private bool active;
    internal event Action? CloseSettings;
    public LauncherSettings Settings { get; } = settings;
    [ObservableProperty] public partial bool Reordering { get; private set; } = reordering;
    [ObservableProperty] public partial IReadOnlyList<FavoriteRow> Favorites { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<EntryRowModel> IconPreview { get; private set; } = [];
    [ObservableProperty] public partial Option[] Apps { get; private set; } = [];
    [ObservableProperty] public partial Option[] Packs { get; private set; } = [];
    [ObservableProperty] public partial bool NeedsNotifications { get; private set; }
    [ObservableProperty] public partial bool NeedsUsage { get; private set; }

    public ThemeChoice[] Themes { get; } = Enum.GetValues<ThemeChoice>();
    public AppLabelSize[] LabelSizes { get; } = [AppLabelSize.XS, AppLabelSize.Small, AppLabelSize.Medium, AppLabelSize.Large, AppLabelSize.XL];
    public string[] ClockFormats { get; } = ["Date and time", "Date only", "Time only"];
    public int ClockFormat { get => (int)Settings.ClockDisplay; set => Settings.ClockDisplay = (ClockDisplay)value; }
    public IReadOnlyList<HapticOption> HapticEffects => android.Feedback.Effects;
    public HapticOption SelectedHaptic
    {
        get => android.Feedback.Resolve(Settings.SelectedEffect);
        set
        {
            if (value is not null && value != SelectedHaptic)
            {
                Settings.SelectedEffect = value.Kind;
            }
        }
    }

    internal void Resume()
    {
        active = true;
        catalog.Changed += CatalogChanged;
        Settings.PropertyChanged += SettingsChanged;
        android.Permissions.Changed += RefreshAccess;
        android.Notifications.BadgesChanged += UpdateDots;
        CatalogChanged();
        RefreshAccess();
    }

    internal void Pause()
    {
        active = false;
        catalog.Changed -= CatalogChanged;
        Settings.PropertyChanged -= SettingsChanged;
        android.Permissions.Changed -= RefreshAccess;
        android.Notifications.BadgesChanged -= UpdateDots;
    }

    private void CatalogChanged()
    {
        RefreshChoices();
        RefreshRows();
    }

    private void SettingsChanged(object? sender, PropertyChangedEventArgs change)
    {
        switch (change.PropertyName)
        {
            case nameof(Settings.FavoriteEntryIds) or nameof(Settings.LabelSize) or nameof(Settings.ShowHomeIcons)
                or nameof(Settings.IconPack) or nameof(Settings.IconSizeDp):
                RefreshRows();
                break;
            case nameof(Settings.NotificationDotsEnabled) or nameof(Settings.NowPlayingEnabled) or nameof(Settings.ShowDailyActivity):
                RefreshAccess();
                break;
            case nameof(Settings.SelectedEffect):
                OnPropertyChanged(nameof(SelectedHaptic));
                break;
        }
    }

    private void RefreshRows()
    {
        var style = new RowStyle(Settings);
        var icons = Settings.ShowHomeIcons ? catalog : null;
        var favorites = catalog.Current.Favorites(Settings.FavoriteEntryIds).ToArray();
        var rows = new List<FavoriteRow>();
        foreach (var entry in favorites)
        {
            var row = new FavoriteRow(entry, style, icons);
            if (rows.LastOrDefault() is { } above)
            {
                row.Up = above.Down = new RelayCommand(() => Swap(above.Entry!.Id, entry.Id));
            }
            rows.Add(row);
        }
        Favorites = rows;
        UpdateDots();
        IconPreview = favorites.Concat(catalog.Current.All).Where(entry => entry.Target is AppTarget)
            .DistinctBy(entry => entry.Id).Take(2).Select(entry => new EntryRowModel(entry, style, catalog)).ToArray();
    }

    private void UpdateDots()
    {
        foreach (var row in Favorites)
        {
            row.UpdateDot(android.Notifications.Badges);
        }
    }

    private void Swap(string upper, string lower)
    {
        if (active && Reordering)
        {
            Settings.SwapFavorites(upper, lower);
        }
    }

    private void RefreshAccess()
    {
        NeedsUsage = Settings.ShowDailyActivity && !android.Permissions.UsageGranted;
        NeedsNotifications = (Settings.NotificationDotsEnabled || Settings.NowPlayingEnabled) && !android.Permissions.NotificationsGranted;
    }

    private void RefreshChoices()
    {
        var apps = new List<Option> { new("", "System default") };
        foreach (var entry in catalog.Current.All.Where(e => e.Target is AppTarget))
        {
            var suffix = entry.ProfileKind switch
            {
                LauncherProfileKind.Work => " (Work)",
                LauncherProfileKind.Other => " (Other profile)",
                _ => ""
            };
            apps.Add(new(entry.Id, entry.Label + suffix));
        }
        foreach (var id in new[] { Settings.ClockAppId, Settings.WellbeingAppId })
        {
            if (apps.All(a => a.Id != id))
            {
                apps.Add(new(id, "Unavailable"));
            }
        }

        Apps = apps.ToArray();
        var packs = new List<Option> { new("", "System icons") };
        packs.AddRange(catalog.Packs.Select(p => new Option(p.PackageName, p.Label)));
        var selectedPack = Settings.IconPack;
        if (packs.All(pack => pack.Id != selectedPack))
        {
            packs.Add(new(selectedPack, $"Unavailable ({selectedPack})"));
        }
        Packs = packs.ToArray();
    }

    [RelayCommand]
    private void Reorder()
    {
        if (active)
        {
            Reordering = true;
        }
    }

    [RelayCommand]
    private void Back()
    {
        if (Reordering)
        {
            Reordering = false;
        }
        else
        {
            CloseSettings?.Invoke();
        }
    }
}
