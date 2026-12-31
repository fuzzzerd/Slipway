using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Slipway.Models;

namespace Slipway.ViewModels;

internal sealed partial class HomeViewModel
{
    [ObservableProperty] public partial HomeState State { get; private set; } = new();
    private LauncherList AppList => catalog.Current.GroupsFor(Settings.SeparateWorkApps);

    public string Query
    {
        get => State.Query;
        set
        {
            if (IsActive && State.Searching && value != Query)
            {
                Navigate(State with { Query = value ?? "" });
            }
        }
    }

    [RelayCommand] private void Home()
    {
        Actions = null;
        Navigate(new HomeState { Slots = State.Slots });
    }

    [RelayCommand] private void Back()
    {
        if (Actions is not null)
        {
            Actions = null;
        }
        else if (State.Preview is not null)
        {
            CancelPreview();
        }
        else if (!State.IsHome)
        {
            Home();
        }
    }

    [RelayCommand] private void Preview(string group)
    {
        if (CanUseList && AppList.Groups.Contains(group))
        {
            Navigate(State with { Preview = group });
        }
    }

    [RelayCommand] private void CancelPreview()
    {
        if (State.Preview is not null)
        {
            Navigate(State with { Preview = null });
        }
    }

    [RelayCommand] private void Activate(string slot)
    {
        if (!CanUseList)
        {
            return;
        }

        if (slot == HomeState.Settings)
        {
            CancelPreview();
            OpenSettings?.Invoke();
        }
        else if (slot == HomeState.Search || AppList.Groups.Contains(slot))
        {
            Navigate(new HomeState(slot, slot == HomeState.Search ? Query : "") { Slots = State.Slots });
        }
    }

    [RelayCommand] private void OpenAppList()
    {
        // Swiping up is a Home shortcut for the list's first group. Elsewhere the same motion is
        // only scrolling, and a list with no groups cannot be opened.
        if (CanUseList && State.IsHome && AppList.Groups is [var first, ..])
        {
            Navigate(new HomeState(first, "") { Slots = State.Slots });
        }
    }

    private void Navigate(HomeState next, bool refresh = false)
    {
        // Letters share one scrollable list. The view clips it during a preview.
        var reuse = !refresh && State.Browsing && next.Browsing && State.IsWork == next.IsWork;
        var rows = reuse ? State.Rows : BuildRows(next);
        var queryChanged = Query != next.Query;
        State = next with { Rows = rows };
        if (queryChanged)
        {
            OnPropertyChanged(nameof(Query));
        }
    }
}
