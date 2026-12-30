using System.Collections.Frozen;
using System.Text;

namespace Slipway.Models;

internal enum CatalogStatus { Loading, Failed, Ready }

internal sealed class LauncherEntries
{
    private readonly FrozenDictionary<string, LauncherEntry> byId;
    private LauncherList? grouped;
    internal CatalogStatus Status { get; } = CatalogStatus.Ready;
    internal IReadOnlyList<LauncherEntry> All { get; }

    internal LauncherEntries(IEnumerable<LauncherEntry> entries)
    {
        byId = entries.ToFrozenDictionary(entry => entry.Id, StringComparer.Ordinal);
        All = byId.Values.OrderBy(entry => entry.Label, StringComparer.CurrentCulture)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal).ToList().AsReadOnly();
    }

    private LauncherEntries(CatalogStatus status) : this([]) => Status = status;
    internal static LauncherEntries Loading { get; } = new(CatalogStatus.Loading);
    internal static LauncherEntries Failed { get; } = new(CatalogStatus.Failed);

    internal LauncherEntry? Find(string id) => byId.GetValueOrDefault(id);

    internal IEnumerable<LauncherEntry> Favorites(IEnumerable<string> ids) =>
        ids.Select(Find).OfType<LauncherEntry>();

    internal LauncherList GroupsFor(bool separateWork)
    {
        if (grouped is null || grouped.SeparateWork != separateWork)
        {
            grouped = new LauncherList(All, separateWork);
        }

        return grouped;
    }

    internal IEnumerable<LauncherEntry> Search(string text) =>
        All.Where(entry => entry.Label.Contains(text, StringComparison.CurrentCultureIgnoreCase));
}

internal sealed class LauncherList
{
    internal const string Work = "work";
    private readonly Dictionary<string, LauncherEntry[]> groups;
    internal bool SeparateWork { get; }
    internal IReadOnlyList<string> Groups { get; }
    internal IReadOnlyList<LauncherEntry> this[string group] => groups[group];

    internal LauncherList(IReadOnlyList<LauncherEntry> entries, bool separateWork)
    {
        SeparateWork = separateWork;
        groups = entries.GroupBy(entry => separateWork && entry.ProfileKind == LauncherProfileKind.Work
                ? Work : Initial(entry.Label))
            .ToDictionary(group => group.Key, group => group.ToArray());
        Groups = groups.Keys.OrderBy(group => group switch { Work => char.MinValue, "#" => char.MaxValue, _ => group[0] }).ToArray();
    }

    internal IEnumerable<string> VisibleGroups(bool work) =>
        work ? [Work] : Groups.Where(group => group != Work);

    private static string Initial(string label)
    {
        var normalized = label.TrimStart().Normalize(NormalizationForm.FormD);
        var initial = normalized.Length == 0 ? '#' : char.ToUpperInvariant(normalized[0]);
        return initial is >= 'A' and <= 'Z' ? initial.ToString() : "#";
    }
}
