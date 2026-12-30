using System.Collections.Immutable;

namespace Slipway.Models;

internal enum LauncherProfileKind { Personal, Work, Other }

// A package can have several launch entries and can be installed in more than one profile.
internal readonly record struct LauncherAppIdentity(long ProfileSerial, string PackageName);

internal sealed record AppShortcut(string Id, string Label, bool IsPinned);

internal abstract record LaunchTarget(LauncherAppIdentity App);
internal sealed record AppTarget(LauncherAppIdentity App, string ActivityName) : LaunchTarget(App);
internal sealed record ShortcutTarget(LauncherAppIdentity App, string ShortcutId) : LaunchTarget(App);

internal sealed record LauncherEntry
{
    internal string Id { get; }
    internal string Label { get; }
    internal LauncherProfileKind ProfileKind { get; }
    internal LaunchTarget Target { get; }
    internal ImmutableArray<AppShortcut> AppShortcuts { get; }

    internal LauncherEntry(string? label, LauncherProfileKind profileKind, AppTarget target, ImmutableArray<AppShortcut> shortcuts)
        : this(label, profileKind, target, $"app:{target.App.ProfileSerial}:{target.App.PackageName}/{target.ActivityName}", shortcuts) { }

    internal LauncherEntry(string? label, LauncherProfileKind profileKind, ShortcutTarget target)
        : this(label, profileKind, target, $"shortcut:{target.App.ProfileSerial}:{target.App.PackageName}:{target.ShortcutId}", []) { }

    private LauncherEntry(string? label, LauncherProfileKind profileKind, LaunchTarget target, string id, ImmutableArray<AppShortcut> shortcuts)
    {
        Label = label ?? target.App.PackageName;
        ProfileKind = profileKind;
        Target = target;
        Id = id;
        AppShortcuts = shortcuts;
    }
}
