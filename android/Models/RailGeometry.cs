namespace Slipway.Models;

// All distances are in density-independent pixels, relative to the inset Home surface.
internal readonly record struct RailGeometry(float Width, float Height, int Count)
{
    internal float Baseline => Width - 32;
    private float Bottom => Height - Math.Min(Height * .08f, 64);
    private float Length => Math.Min(Height * .6f, Count * 22.4f);
    private float Top => Bottom - Length;
    private float Slot => Length / Count;

    internal bool Contains(float x, float y) => Math.Abs(x - Baseline) <= 22 && y >= Top && y <= Bottom;
    internal float Center(int index) => Top + (index + .5f) * Slot;

    internal RailBend Bend(float x, float y, int arcDepth, int arcSpread)
    {
        var touchY = Math.Clamp(y, Top, Bottom);
        var index = Math.Clamp((int)((touchY - Top) / Slot), 0, Count - 1);
        var span = Width * .4f * (arcSpread / 75f);
        var crest = Math.Clamp(x - Width * .2f * (arcDepth / 75f), Math.Min(8, Baseline), Baseline);
        var radius = Math.Min(Math.Clamp(Width * .05f, 14, 26), Math.Min(Width, Height) / 2);
        var left = crest - radius - 12;
        var badgeX = left >= radius ? left : x + radius + 22;
        return new RailBend(index, touchY, crest - Baseline, span,
            Math.Clamp(badgeX, radius, Width - radius), Math.Clamp(y, radius, Height - radius), radius);
    }
}

internal readonly record struct RailBend(int Index, float TouchY, float Depth, float Span,
    float BadgeX, float BadgeY, float Radius)
{
    // The slots stay fixed for hit testing. Only the glyphs follow the finger.
    internal float Offset(float centerY)
    {
        var distance = Math.Abs(centerY - TouchY) / Span;
        if (distance >= 1)
        {
            return 0;
        }

        var weight = MathF.Cos(MathF.PI / 2 * distance);
        return Depth * weight * weight;
    }
}
