using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Slipway.Platform;

internal static class AndroidImage
{
    internal static Bitmap Copy(Android.Graphics.Bitmap source)
    {
        // GetPixels returns straight ARGB integers, stored as BGRA bytes on Android.
        var size = new PixelSize(source.Width, source.Height);
        var pixels = new int[size.Width * size.Height];
        source.GetPixels(pixels, 0, size.Width, 0, 0, size.Width, size.Height);
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Unpremul, handle.AddrOfPinnedObject(),
                size, new Vector(96, 96), size.Width * sizeof(int));
        }
        finally
        {
            handle.Free();
        }
    }
}
