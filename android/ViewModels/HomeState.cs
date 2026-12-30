using Avalonia.Media;
using Slipway.Models;

namespace Slipway.ViewModels;

public enum RailGesture { Preview, Tap, Hold }
public sealed record RailSlot(string Key, string? Glyph, string Name, RailGesture Gesture = RailGesture.Preview, Geometry? Icon = null);

internal sealed record HomeState(string? Destination = null, string Query = "", string? Preview = null)
{
    internal const string Search = "search";
    internal const string Settings = "settings";
    public static Geometry WorkIcon { get; } = Geometry.Parse("M4,3 V1 H8 V3 H11 V10 H1 V3 Z M5,3 H7 V2 H5 Z M2,5 V6 H5 V7 H7 V6 H10 V5 Z");
    public IReadOnlyList<EntryRowModel> Rows { get; init; } = [];
    public RailSlot[] Slots { get; init; } = [];
    public string? Selected => Preview ?? Destination;
    public bool IsHome => Selected is null;
    public bool Searching => Selected == Search;
    internal bool IsWork => Selected == LauncherList.Work;
    internal bool Browsing => !IsHome && !Searching;

    internal HomeState Refresh(IReadOnlyList<string> groups)
    {
        var destination = Destination;
        if (destination is not (null or Search) && !groups.Contains(destination))
        {
            // A missing Work profile must not silently switch to personal apps.
            destination = destination == LauncherList.Work ? null : groups.FirstOrDefault(group => group != LauncherList.Work);
        }

        // Keep the fixed touch targets throughout a preview gesture.
        var slots = Slots;
        if (slots.Length != groups.Count + 2 || !slots.Skip(2).Select(slot => slot.Key).SequenceEqual(groups))
        {
            slots = [new(Search, "⌕", "Search apps", RailGesture.Tap), new(Settings, "⚙", "Settings", RailGesture.Hold),
                .. groups.Select(group => group == LauncherList.Work
                    ? new RailSlot(group, null, "Work apps", Icon: WorkIcon) : new RailSlot(group, group, group))];
        }
        return this with { Destination = destination, Preview = null, Slots = slots };
    }
}
