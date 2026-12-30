using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Slipway.Models;
using Slipway.Platform;
using Image = Avalonia.Media.Imaging.Bitmap;

namespace Slipway.Services.Catalog;

internal sealed class IconRenderer(Context context, LauncherApps apps, CatalogReader reader)
{
    private const int MemoryCacheLimit = 128;
    private readonly SemaphoreSlim workers = new(3);
    private readonly OrderedDictionary<(string EntryId, int SizeDp, IconPack? Pack), Task<Image?>> loads = new();

    internal void Clear() => loads.Clear();

    internal Task<Image?> LoadAsync(LauncherEntry entry, int sizeDp, IconPack? pack)
    {
        var key = (entry.Id, sizeDp, pack);
        if (!loads.TryGetValue(key, out var load))
        {
            if (loads.Count >= MemoryCacheLimit)
            {
                loads.RemoveAt(0);
            }

            load = LoadBitmapAsync(entry, sizeDp, pack);
            loads.Add(key, load);
        }
        return load;
    }

    private async Task<Image?> LoadBitmapAsync(LauncherEntry entry, int sizeDp, IconPack? pack)
    {
        await workers.WaitAsync();
        try
        {
            var metrics = context.Resources!.DisplayMetrics!;
            var pixels = (int)Math.Round(sizeDp * metrics.Density);
            var density = Math.Clamp((int)metrics.DensityDpi * 2, 320, 640);
            return await Task.Run(() => Render(new(entry, pixels, density, pack)));
        }
        catch (Exception error) when (error is Java.Lang.SecurityException or Java.Lang.IllegalStateException or
            Android.Content.Res.Resources.NotFoundException or PackageManager.NameNotFoundException or IOException)
        {
            return null;
        }
        finally
        {
            workers.Release();
        }
    }

    // Resolve on the rendering worker. No row or scan retains an Android activity or shortcut handle.
    private Drawable? LoadIcon(IconRequest request)
    {
        var target = request.Entry.Target;
        if (reader.Profile(target.App) is not { } profile)
        {
            return null;
        }
        if (target is AppTarget app)
        {
            using var component = new ComponentName(app.App.PackageName, app.ActivityName);
            using var intent = new Intent(Intent.ActionMain).SetComponent(component);
            using var activity = apps.ResolveActivity(intent, profile);
            return activity?.GetIcon(request.Density);
        }

        using var info = reader.FindPinned(profile, (ShortcutTarget)target);
        return info is null ? null : apps.GetShortcutIconDrawable(info, request.Density);
    }

    private Image? Render(IconRequest request)
    {
        // A filtered 2:1 reduction samples all four source pixels.
        var size = request.Pixels * 2;
        using var bitmap = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!);
        using var canvas = new Canvas(bitmap);
        // Shortcut icons always come from their publisher.
        if (request.Entry.Target is not AppTarget app || request.Pack?.Contents.Value is not { } pack ||
            !DrawPackIcon(canvas, request, app, pack))
        {
            using var icon = LoadIcon(request);
            if (icon is null)
            {
                return null;
            }
            DrawCentered(canvas, icon, size);
        }
        using var scaled = Bitmap.CreateScaledBitmap(bitmap, request.Pixels, request.Pixels, true);
        return AndroidImage.Copy(scaled);
    }

    private bool DrawPackIcon(Canvas canvas, IconRequest request, AppTarget app, PackContents pack)
    {
        try
        {
            var component = $"{app.App.PackageName}/{app.ActivityName}";
            if (pack.Mappings.TryGetValue(component, out var name))
            {
                using var mapped = pack.LoadDrawable(name, request.Density);
                if (mapped is null)
                {
                    return false;
                }
                DrawCentered(canvas, mapped, canvas.Width);
                return true;
            }

            return pack.Backgrounds.Count > 0 && DrawPackFallback(canvas, request, pack);
        }
        catch (Java.Lang.RuntimeException)
        {
            canvas.DrawColor(Color.Transparent, PorterDuff.Mode.Clear!);
            return false;
        }
    }

    private bool DrawPackFallback(Canvas canvas, IconRequest request, PackContents pack)
    {
        // Keep the same background across restarts and pack updates.
        var seed = SHA256.HashData(Encoding.UTF8.GetBytes(request.Entry.Id));
        var index = BinaryPrimitives.ReadUInt16BigEndian(seed) % pack.Backgrounds.Count;
        using var background = pack.LoadDrawable(pack.Backgrounds[index], request.Density);
        if (background is null)
        {
            return false;
        }

        using var mask = pack.LoadDrawable(pack.Mask, request.Density);
        using var overlay = pack.LoadDrawable(pack.Overlay, request.Density);
        if ((pack.Mask is not null && mask is null) || (pack.Overlay is not null && overlay is null))
        {
            return false;
        }

        using var icon = LoadIcon(request);
        if (icon is null)
        {
            return false;
        }

        DrawComposition(canvas, background, icon, mask, overlay, Math.Max(1, (int)Math.Round(canvas.Width * pack.Scale)));
        return true;
    }

    private static void DrawComposition(Canvas canvas, Drawable background, Drawable icon, Drawable? mask, Drawable? overlay, int iconSize)
    {
        DrawLayer(canvas, background);
        if (mask is null)
        {
            DrawCentered(canvas, icon, iconSize);
        }
        else
        {
            DrawMaskedIcon(canvas, icon, iconSize, mask);
        }

        if (overlay is not null)
        {
            DrawLayer(canvas, overlay);
        }
    }

    private static void DrawMaskedIcon(Canvas canvas, Drawable icon, int iconSize, Drawable mask)
    {
        using var layer = Bitmap.CreateBitmap(canvas.Width, canvas.Height, Bitmap.Config.Argb8888!);
        using var iconCanvas = new Canvas(layer);
        DrawCentered(iconCanvas, icon, iconSize);

        using var maskBitmap = Bitmap.CreateBitmap(canvas.Width, canvas.Height, Bitmap.Config.Argb8888!);
        using var maskCanvas = new Canvas(maskBitmap);
        DrawLayer(maskCanvas, mask);
        // ADW's iconmask erases the opaque part of the mask from the icon layer only.
        using var erase = new PorterDuffXfermode(PorterDuff.Mode.DstOut!);
        using var paint = new Paint();
        paint.SetXfermode(erase);
        iconCanvas.DrawBitmap(maskBitmap, 0, 0, paint);
        canvas.DrawBitmap(layer, 0, 0, null);
    }

    private static void DrawLayer(Canvas canvas, Drawable layer)
    {
        layer.SetBounds(0, 0, canvas.Width, canvas.Height);
        layer.Draw(canvas);
    }

    private static void DrawCentered(Canvas canvas, Drawable icon, int size)
    {
        var width = icon.IntrinsicWidth;
        var height = icon.IntrinsicHeight;
        if (width <= 0 || height <= 0)
        {
            width = height = size;
        }

        var scale = size / (double)Math.Max(width, height);
        var drawnWidth = Math.Max(1, (int)Math.Round(width * scale));
        var drawnHeight = Math.Max(1, (int)Math.Round(height * scale));
        var left = (canvas.Width - drawnWidth) / 2;
        var top = (canvas.Height - drawnHeight) / 2;
        icon.SetBounds(left, top, left + drawnWidth, top + drawnHeight);
        icon.Draw(canvas);
    }

    private sealed record IconRequest(LauncherEntry Entry, int Pixels, int Density, IconPack? Pack);
}
