using System.ComponentModel;
using System.Runtime.CompilerServices;
using Android.Content;
using Slipway.Models;

namespace Slipway.Services;

internal sealed record SettingRange(int Min, int Max, int Default, int Step = 1)
{
    internal bool Contains(int value) => value >= Min && value <= Max && (value - Min) % Step == 0;
}

internal sealed class LauncherSettings : Java.Lang.Object, INotifyPropertyChanged, ISharedPreferencesOnSharedPreferenceChangeListener
{
    private readonly ISharedPreferences store;
    private readonly LauncherCatalog catalog;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal LauncherSettings(ISharedPreferences store, LauncherCatalog catalog)
    {
        this.store = store;
        this.catalog = catalog;
        // The application owns this listener for the lifetime of the preferences.
        store.RegisterOnSharedPreferenceChangeListener(this);
    }

    // Property names are the persisted keys.
    public bool ShowClock { get => Flag(true); set => Write(value); }
    public bool ShowDailyActivity { get => Flag(false); set => Write(value); }
    public bool NotificationDotsEnabled { get => Flag(false); set => Write(value); }
    public bool NowPlayingEnabled { get => Flag(false); set => Write(value); }
    public bool ShowHomeIcons { get => Flag(true); set => Write(value); }
    public bool ShowListIcons { get => Flag(true); set => Write(value); }
    public bool ShowWallpaper { get => Flag(true); set => Write(value); }
    public bool SwipeDownForNotifications { get => Flag(true); set => Write(value); }
    public bool SwipeUpForAppList { get => Flag(true); set => Write(value); }
    public bool SeparateWorkApps { get => Flag(false); set => Write(value); }
    public bool SuppressFavoriteInstructions { get => Flag(false); set => Write(value); }

    public ThemeChoice Theme { get => Choice<ThemeChoice>(); set => WriteChoice(value); }
    public AppLabelSize LabelSize { get => Choice<AppLabelSize>(); set => WriteChoice(value); }
    public ClockDisplay ClockDisplay { get => Choice<ClockDisplay>(); set => WriteChoice(value); }
    public HapticEffect SelectedEffect { get => Choice<HapticEffect>(); set => WriteChoice(value); }

    public SettingRange IconSizes { get; } = new(24, 48, 32, 4);
    public SettingRange ArcPercentages { get; } = new(40, 110, 75, 5);
    public SettingRange Strengths { get; } = new(0, 100, 35);
    public SettingRange Durations { get; } = new(1, 150, 8);

    public int IconSizeDp { get => Number(IconSizes); set => Write(value, IconSizes); }
    public int ArcDepth { get => Number(ArcPercentages); set => Write(value, ArcPercentages); }
    public int ArcSpread { get => Number(ArcPercentages); set => Write(value, ArcPercentages); }
    public int HapticStrength { get => Number(Strengths); set => Write(value, Strengths); }
    public int HapticDurationMs { get => Number(Durations); set => Write(value, Durations); }

    public string ClockAppId { get => Text(); set => Write(value, catalog.ContainsApp); }
    public string WellbeingAppId { get => Text(); set => Write(value, catalog.ContainsApp); }
    public string IconPack { get => Text(); set => Write(value, id => catalog.Packs.Any(pack => pack.PackageName == id)); }

    private bool Flag(bool fallback, [CallerMemberName] string key = "") => store.GetBoolean(key, fallback);
    private int Number(SettingRange range, [CallerMemberName] string key = "")
    {
        var value = store.GetInt(key, range.Default);
        return range.Contains(value) ? value : range.Default;
    }
    private string Text([CallerMemberName] string key = "") => store.GetString(key, "")!;
    private T Choice<T>([CallerMemberName] string key = "") where T : struct, Enum =>
        Enum.TryParse<T>(Text(key), out var choice) && Enum.IsDefined(choice) ? choice : default;

    private void Write(bool value, [CallerMemberName] string key = "") =>
        Apply(editor => editor.PutBoolean(key, value));

    private void Write(int value, SettingRange range, [CallerMemberName] string key = "")
    {
        if (!range.Contains(value))
        {
            throw new ArgumentOutOfRangeException(key, value, $"Expected {range.Min}–{range.Max} in steps of {range.Step}.");
        }
        Apply(editor => editor.PutInt(key, value));
    }

    private void WriteChoice<T>(T value, [CallerMemberName] string key = "") where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(key, value, "Unknown setting choice.");
        }
        if (!value.Equals(Choice<T>(key)))
        {
            Apply(editor => editor.PutString(key, value.ToString()));
        }
    }

    private void Write(string? value, Func<string, bool> available, [CallerMemberName] string key = "")
    {
        // Replacing a ComboBox's choices can temporarily clear its selection.
        if (value is not null && value != Text(key) && (value.Length == 0 || available(value)))
        {
            Apply(editor => editor.PutString(key, value));
        }
    }

    private void Apply(Action<ISharedPreferencesEditor> edit)
    {
        using var editor = store.Edit()!;
        edit(editor);
        editor.Apply();
    }

    public void OnSharedPreferenceChanged(ISharedPreferences? preferences, string? key)
    {
        if (key is not null && !key.StartsWith("Favorite.", StringComparison.Ordinal))
        {
            PropertyChanged?.Invoke(this, new(key));
        }
    }

    // Android string sets have no order. Notify once for the whole edit, not once per slot.
    internal IEnumerable<string> FavoriteEntryIds => ReadFavorites();

    private List<string> ReadFavorites()
    {
        var ids = new List<string>();
        while (store.GetString($"Favorite.{ids.Count}", null) is { } id)
        {
            ids.Add(id);
        }
        return ids;
    }

    internal void SetFavorite(string id, bool favorite)
    {
        var ids = ReadFavorites();
        if (ids.Contains(id) == favorite || favorite && catalog.Current.Find(id) is null)
        {
            return;
        }
        if (favorite)
        {
            ids.Add(id);
        }
        else
        {
            ids.Remove(id);
        }
        SaveFavorites(ids);
    }

    internal void SwapFavorites(string upperId, string lowerId)
    {
        var ids = ReadFavorites();
        var upper = ids.IndexOf(upperId);
        if (upper < 0 || catalog.Current.Find(upperId) is null)
        {
            return;
        }
        // Hidden entries keep their slots. Reject a pair that is no longer adjacent on screen.
        var lower = ids.FindIndex(upper + 1, id => catalog.Current.Find(id) is not null);
        if (lower < 0 || ids[lower] != lowerId)
        {
            return;
        }
        (ids[upper], ids[lower]) = (ids[lower], ids[upper]);
        SaveFavorites(ids);
    }

    private void SaveFavorites(List<string> ids)
    {
        using var editor = store.Edit()!;
        for (var index = 0; index < ids.Count; index++)
        {
            editor.PutString($"Favorite.{index}", ids[index]);
        }
        editor.Remove($"Favorite.{ids.Count}");
        editor.Apply();
        PropertyChanged?.Invoke(this, new(nameof(FavoriteEntryIds)));
    }
}
