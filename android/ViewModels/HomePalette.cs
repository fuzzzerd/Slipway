using Brush = Avalonia.Media.Immutable.ImmutableSolidColorBrush;

namespace Slipway.ViewModels;

internal sealed class HomePalette
{
    internal bool Dark { get; }
    internal bool DarkInk { get; }
    internal uint Canvas { get; }
    public bool Wallpaper { get; }
    public Brush Panel { get; }
    public Brush PanelText { get; }
    public Brush Ink { get; }
    public Brush Background { get; }

    internal HomePalette(bool dark, bool wallpaper, bool darkInk)
    {
        Dark = dark;
        Wallpaper = wallpaper;
        DarkInk = darkInk;
        Canvas = dark ? 0xff151417 : 0xfff7f4f6;
        Panel = new(Canvas);
        PanelText = new(dark ? 0xfff7f2f6 : 0xff211d23);
        Ink = wallpaper ? new Brush(darkInk ? 0xff000000 : 0xffffffff) : PanelText;
        Background = wallpaper ? new Brush(0u) : Panel;
    }
}
