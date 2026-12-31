using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Slipway.Models;

namespace Slipway.ViewModels;

internal sealed record EntryAction(string Label, IRelayCommand Run);
internal sealed record EntryActions(string Id, string Title, IReadOnlyList<EntryAction> Choices);

internal sealed partial class HomeViewModel
{
    [ObservableProperty] public partial EntryActions? Actions { get; private set; }

    private void CatalogChanged()
    {
        Actions = null;
        RefreshEntries();
    }

    private void RefreshEntries() => Navigate(State.Refresh(AppList.Groups), refresh: true);

    private IReadOnlyList<EntryRowModel> BuildRows(HomeState state)
    {
        var entries = catalog.Current;
        if (state.Searching && string.IsNullOrWhiteSpace(state.Query))
        {
            return [];
        }
        if (entries.Status != CatalogStatus.Ready)
        {
            return [new(entries.Status == CatalogStatus.Loading ? "Loading apps…" : "Android couldn’t load your apps. Reopen Home to try again.")];
        }

        var icons = (state.IsHome ? Settings.ShowHomeIcons : Settings.ShowListIcons) ? catalog : null;
        var style = new RowStyle(Settings);
        EntryRowModel Create(LauncherEntry entry)
        {
            var row = new EntryRowModel(entry, style, icons);
            row.UpdateDot(android.Notifications.Badges);
            return row;
        }

        if (state.Browsing)
        {
            var rows = new List<EntryRowModel>();
            var list = AppList;
            foreach (var group in list.VisibleGroups(state.IsWork))
            {
                var title = group switch { LauncherList.Work => "Work apps", "#" => "Numbers & other", _ => group };
                rows.Add(new(title, group));
                rows.AddRange(list[group].Select(Create));
            }
            return rows;
        }

        var source = state.Searching ? entries.Search(state.Query.Trim()) : entries.Favorites(Settings.FavoriteEntryIds);
        var results = source.Select(Create).ToArray();
        // Home explains how to add a favorite when none are set, unless the user suppressed the instructions.
        if (results.Length > 0 || !state.Searching && Settings.SuppressFavoriteInstructions && entries.All.Count > 0)
        {
            return results;
        }
        var empty = state.Searching ? "No apps match your search." : entries.All.Count == 0
            ? "No apps or shortcuts to show." : "Find an app, then long-press it to add it to Favorites.";
        return [new(empty)];
    }

    private void UpdateDots()
    {
        foreach (var row in State.Rows)
        {
            row.UpdateDot(android.Notifications.Badges);
        }
    }

    private bool CanUseList => IsActive && Actions is null;

    [RelayCommand] private void Launch(LauncherEntry entry)
    {
        if (CanUseList)
        {
            catalog.Launch(entry.Id);
        }
    }

    [RelayCommand] private void ShowActions(LauncherEntry entry)
    {
        if (CanUseList && catalog.Current.Find(entry.Id) is { } current)
        {
            Actions = MenuFor(current);
        }
    }

    private EntryActions MenuFor(LauncherEntry entry)
    {
        var choices = new List<EntryAction>();
        var id = entry.Id;
        var menu = new EntryActions(id, entry.Label, choices.AsReadOnly());
        var favorite = Settings.FavoriteEntryIds.Contains(id);
        Add(favorite ? "Remove from favorites" : "Add to favorites", () => Settings.SetFavorite(id, !favorite));

        if (entry.Target is AppTarget)
        {
            Add("App info", () => catalog.OpenAppInfo(id));
        }

        foreach (var shortcut in entry.AppShortcuts)
        {
            Add(shortcut.Label, () => catalog.OpenShortcut(id, shortcut.Id));
            if (!shortcut.IsPinned)
            {
                Add($"Pin shortcut: {shortcut.Label}", () => catalog.PinShortcut(id, shortcut.Id));
            }
        }
        Add("Close", null);
        return menu;

        void Add(string label, Action? run) => choices.Add(new(label, new RelayCommand(() =>
        {
            if (!IsActive || !ReferenceEquals(Actions, menu))
            {
                return;
            }

            Actions = null;
            run?.Invoke();
        })));
    }
}
