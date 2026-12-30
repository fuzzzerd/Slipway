using Android.Content;
using Android.Content.PM;
using Android.OS;
using Avalonia.Media.Imaging;
using Slipway.Models;
using Slipway.Services.Catalog;

namespace Slipway.Services;

internal sealed record PackChoice(string PackageName, string Label);

internal sealed partial class LauncherCatalog(Context context, LauncherApps apps, CatalogReader reader, PackageManager packages)
{
    private readonly IconRenderer icons = new(context, apps, reader);
    private IconPacks packs = IconPacks.Empty;
    private PackageObserver? observer;
    private bool refreshing;
    private bool pending;

    internal event Action? Changed;
    internal LauncherEntries Current { get; private set; } = LauncherEntries.Loading;
    internal IReadOnlyList<PackChoice> Packs => packs.Options;

    internal void SetActive(bool active)
    {
        if (active && observer is null)
        {
            observer = new PackageObserver(this);
            apps.RegisterCallback(observer);
            RequestRefresh();
        }
        else if (!active && observer is not null)
        {
            apps.UnregisterCallback(observer);
            observer.Dispose();
            observer = null;
        }
    }

    internal Task<Bitmap?> LoadIconAsync(LauncherEntry entry, int sizeDp, string packageName) =>
        icons.LoadAsync(entry, sizeDp, packs.Find(packageName));

    internal async void RequestRefresh()
    {
        // Coalesce changes during a scan without losing the last package or shortcut update.
        if (refreshing)
        {
            pending = true;
            return;
        }

        refreshing = true;
        do
        {
            pending = false;
            try
            {
                (Current, packs) = await Task.Run(() => (reader.Scan(), packs.Discover(packages)));
                icons.Clear();
            }
            catch (Java.Lang.RuntimeException error) when (error is Java.Lang.SecurityException or Java.Lang.IllegalStateException)
            {
                Android.Util.Log.Warn(nameof(LauncherCatalog), $"Catalog scan failed: {error.Message}");
                if (Current.Status != CatalogStatus.Loading)
                {
                    continue;
                }
                Current = LauncherEntries.Failed;
            }
            Changed?.Invoke();
        } while (pending);
        refreshing = false;
    }

    private sealed class PackageObserver(LauncherCatalog catalog) : LauncherApps.Callback
    {
        public override void OnPackageAdded(string? packageName, UserHandle? user) => Refresh();
        public override void OnPackageChanged(string? packageName, UserHandle? user) => Refresh();
        public override void OnPackageRemoved(string? packageName, UserHandle? user) => Refresh();
        public override void OnPackagesAvailable(string[]? packageNames, UserHandle? user, bool replacing) => Refresh();
        public override void OnPackagesUnavailable(string[]? packageNames, UserHandle? user, bool replacing) => Refresh();
        public override void OnShortcutsChanged(string? packageName, IList<ShortcutInfo>? shortcuts, UserHandle? user) => Refresh();

        private void Refresh()
        {
            if (catalog.observer == this)
            {
                catalog.RequestRefresh();
            }
        }
    }
}
