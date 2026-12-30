using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Slipway.Models;
using Slipway.Services;

namespace Slipway.ViewModels;

internal sealed class RowStyle(LauncherSettings settings)
{
    internal string Pack { get; } = settings.IconPack;
    internal int IconSize { get; } = settings.IconSizeDp;
    internal double LabelSize { get; } = 18 + 2 * (int)settings.LabelSize;
}

internal partial class EntryRowModel(string text, string? group = null) : ObservableObject
{
    private readonly LauncherCatalog? icons;
    private readonly RowStyle? style;
    private bool requested;

    internal EntryRowModel(LauncherEntry entry, RowStyle style, LauncherCatalog? icons) : this(entry.Label)
    {
        Entry = entry;
        this.style = style;
        this.icons = icons;
    }

    public LauncherEntry? Entry { get; }
    public string Text => text;
    internal string? Group => group;
    public bool IsEntry => Entry is not null;
    public bool ShowIcon => icons is not null;
    public int IconSize => style?.IconSize ?? 0;
    // Avalonia can render a recycled label while switching to a heading or message.
    public double LabelSize => style?.LabelSize ?? 18;
    public bool IsWork => Entry?.ProfileKind == LauncherProfileKind.Work;
    public bool IsOtherProfile => Entry?.ProfileKind == LauncherProfileKind.Other;
    public bool IsShortcut => Entry?.Target is ShortcutTarget;
    public bool HasBadge => IsWork || IsOtherProfile || IsShortcut;

    [ObservableProperty] public partial Bitmap? Icon { get; private set; }
    [ObservableProperty] public partial string? Fallback { get; private set; }
    [ObservableProperty] public partial bool HasDot { get; private set; }

    internal void UpdateDot(IReadOnlySet<LauncherAppIdentity> badges) =>
        HasDot = Entry?.Target is AppTarget app && badges.Contains(app.App);

    internal async Task LoadIconAsync()
    {
        if (requested || icons is null || Entry is null || style is null)
        {
            return;
        }

        requested = true;
        Icon = await icons.LoadIconAsync(Entry, IconSize, style.Pack);
        Fallback = Icon is null && Text.Length > 0 ? StringInfo.GetNextTextElement(Text) : null;
    }
}
