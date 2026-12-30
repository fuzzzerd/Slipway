using System.Collections.Immutable;
using System.Xml;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics.Drawables;

namespace Slipway.Services.Catalog;

internal sealed class IconPacks(IReadOnlyDictionary<string, IconPack> available)
{
    // AndroidManifest.xml declares the same action and category queries.
    private static readonly string[] IconPackDiscoveryIntents =
        ["org.adw.launcher.THEMES", "com.novalauncher.THEME", "com.anddoes.launcher.THEME", "com.teslacoilsw.launcher.THEME"];

    internal static IconPacks Empty { get; } = new(ImmutableDictionary<string, IconPack>.Empty);
    internal IconPack? Find(string packageName) => available.GetValueOrDefault(packageName);

    internal ImmutableArray<PackChoice> Options { get; } = available.Values
        .OrderBy(pack => pack.Label, StringComparer.CurrentCulture)
        .ThenBy(pack => pack.PackageName, StringComparer.Ordinal)
        .Select(pack => new PackChoice(pack.PackageName, pack.Label)).ToImmutableArray();

    internal IconPacks Discover(PackageManager packages)
    {
        var found = new Dictionary<string, IconPack>(StringComparer.Ordinal);
        try
        {
            foreach (var theme in IconPackDiscoveryIntents)
            {
                using var action = new Intent(theme);
                using var category = new Intent(Intent.ActionMain);
                category.AddCategory(theme);
                FindPacks(action);
                FindPacks(category);
            }
        }
        catch (Java.Lang.SecurityException exception)
        {
            Android.Util.Log.Warn(nameof(IconPacks), $"Android could not list icon packs: {exception.Message}");
            return this;
        }
        return new IconPacks(found);

        void FindPacks(Intent query)
        {
            foreach (var match in packages.QueryIntentActivities(query, PackageInfoFlags.Activities) ?? [])
            {
                using var activity = match.ActivityInfo;
                using var app = activity?.ApplicationInfo;
                if (activity?.PackageName is not { } package || app is null || found.ContainsKey(package))
                {
                    continue;
                }

                var label = app.LoadLabel(packages) ?? package;
                found.Add(package, new IconPack(package, label, LoadOnDemand(packages, package)));
            }
        }
    }

    // A lazy icon pack must not capture the discovery scope or its previous catalog.
    private static Lazy<PackContents?> LoadOnDemand(PackageManager packages, string package) =>
        new(() => ReadPack(packages, package));

    private static PackContents? ReadPack(PackageManager packages, string package)
    {
        try
        {
            var resources = packages.GetResourcesForApplication(package);
            var filter = resources.GetIdentifier("appfilter", "xml", package);
            if (filter != 0)
            {
                using var reader = resources.GetXml(filter);
                return ReadMappings(reader, resources, package);
            }

            if (resources.Assets is not { } assets)
            {
                return null;
            }

            using var stream = assets.Open("appfilter.xml");
            using var xml = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = 4_000_000
            });
            return ReadMappings(xml, resources, package);
        }
        catch (Exception exception) when (exception is IOException or XmlException or Java.IO.IOException or
            Java.Lang.RuntimeException or PackageManager.NameNotFoundException)
        {
            Android.Util.Log.Warn(nameof(IconPacks), $"Could not read appfilter from {package}: {exception.Message}");
            return null;
        }
    }

    private static PackContents ReadMappings(XmlReader xml, Resources resources, string package)
    {
        var mappings = new Dictionary<string, string>(StringComparer.Ordinal);
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] backgrounds = [];
        string? mask = null;
        string? overlay = null;
        var scale = 1f;
        while (xml.Read())
        {
            if (xml.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            // Android's compiled reader needs sequential attribute access. Reuse one buffer per pack.
            attributes.Clear();
            if (xml.MoveToFirstAttribute())
            {
                do
                {
                    attributes.TryAdd(xml.LocalName, xml.Value);
                }
                while (xml.MoveToNextAttribute());
                xml.MoveToElement();
            }

            switch (xml.LocalName)
            {
                case "item":
                    ReadItem(attributes, mappings);
                    break;
                case "iconback":
                    backgrounds = attributes.Where(attribute => IsDrawableName(attribute.Value) &&
                        attribute.Key.StartsWith("img", StringComparison.Ordinal))
                        .OrderBy(attribute => attribute.Key, StringComparer.Ordinal).Select(attribute => attribute.Value).ToArray();
                    break;
                case "iconmask":
                    mask = attributes.GetValueOrDefault("img1");
                    break;
                case "iconupon":
                    overlay = attributes.GetValueOrDefault("img1");
                    break;
                case "scale":
                    var factor = attributes.GetValueOrDefault("factor");
                    if (float.TryParse(factor, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0 && value <= 1)
                    {
                        scale = value;
                    }
                    break;
            }
        }

        return new PackContents(resources, package, mappings, backgrounds, mask, overlay, scale);
    }

    private static void ReadItem(Dictionary<string, string> attributes, Dictionary<string, string> mappings)
    {
        var component = attributes.GetValueOrDefault("component");
        var drawable = attributes.GetValueOrDefault("drawable");
        const string prefix = "ComponentInfo{";
        if (component is null || !component.StartsWith(prefix, StringComparison.Ordinal) || !component.EndsWith('}') ||
            !IsDrawableName(drawable))
        {
            return;
        }

        using var activity = ComponentName.UnflattenFromString(component[prefix.Length..^1]);
        if (activity?.FlattenToString() is { } key)
        {
            mappings.TryAdd(key, drawable!);
        }
    }

    private static bool IsDrawableName(string? name) => name is { Length: > 0 } &&
        name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
}

internal sealed record IconPack(string PackageName, string Label, Lazy<PackContents?> Contents);

internal sealed record PackContents(Resources Resources, string PackageName, IReadOnlyDictionary<string, string> Mappings,
    IReadOnlyList<string> Backgrounds, string? Mask, string? Overlay, float Scale)
{
    internal Drawable? LoadDrawable(string? name, int density)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        var id = Resources.GetIdentifier(name, "drawable", PackageName);
        if (id == 0)
        {
            id = Resources.GetIdentifier(name, "mipmap", PackageName);
        }
        return id == 0 ? null : Resources.GetDrawableForDensity(id, density, null);
    }
}
