using System.Collections.Immutable;

namespace Slipway.Models;

internal sealed record NowPlayingTrack(string Title, string? Artist,
    PlaybackProgress? Progress, MediaPlayerIdentity? Player, ImmutableArray<NowPlayingControl> Controls, Avalonia.Media.Imaging.Bitmap? Artwork);

internal enum NowPlayingControlKind { Previous, Play, Pause, Next }

// Identity ties an action to the displayed session and track, not just its kind.
internal sealed class NowPlayingControl(NowPlayingControlKind kind)
{
    public NowPlayingControlKind Kind => kind;
    public string Symbol => kind switch
    {
        NowPlayingControlKind.Previous => "⏮",
        NowPlayingControlKind.Next => "⏭",
        NowPlayingControlKind.Play => "▶",
        _ => "Ⅱ"
    };
}

internal sealed record PlaybackProgress(long PositionMs, long DurationMs, float Speed, long SampledAtMs);

internal sealed record MediaPlayerIdentity(string PackageName, long? ProfileSerial);
