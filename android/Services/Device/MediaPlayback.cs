using System.Collections.Immutable;
using Android.Graphics;
using Android.Media.Session;
using Android.OS;
using CommunityToolkit.Mvvm.ComponentModel;
using Slipway.Models;
using Slipway.Platform;
using MediaController = Android.Media.Session.MediaController;
using MediaMetadata = Android.Media.MediaMetadata;

namespace Slipway.Services.Device;

internal sealed class MediaPlayback(MediaSessionManager service, UserManager users, Permissions permissions) : ObservableObject
{
    private const long PauseGraceMs = 30_000;
    private const long PlayActions = PlaybackState.ActionPlay | PlaybackState.ActionPlayPause;
    private readonly Handler handler = new(Looper.MainLooper!);
    private Observer? observer;
    private Selection? selected;
    public NowPlayingTrack? Current => selected?.Track;

    internal void SetActive(bool active)
    {
        if (active == (observer is not null))
        {
            return;
        }
        if (!active)
        {
            var previous = observer!;
            observer = null;
            previous.Stop();
            handler.RemoveCallbacksAndMessages(null);
            Publish(null);
            return;
        }

        observer = new(this, service);
        observer.Start(permissions);
    }

    internal void InvokeControl(NowPlayingControl action)
    {
        Refresh();
        // A button from an old session or track must not control the current player.
        if (selected is not { } playback || !playback.Track.Controls.Contains(action))
        {
            return;
        }

        try
        {
            using var transport = playback.Controller.GetTransportControls()
                ?? throw new InvalidOperationException("Media controller has no transport controls.");
            switch (action.Kind)
            {
                case NowPlayingControlKind.Play: transport.Play(); break;
                case NowPlayingControlKind.Pause: transport.Pause(); break;
                case NowPlayingControlKind.Previous: transport.SkipToPrevious(); break;
                case NowPlayingControlKind.Next: transport.SkipToNext(); break;
                default: throw new ArgumentOutOfRangeException(nameof(action));
            }
        }
        catch (Java.Lang.SecurityException exception)
        {
            permissions.RefreshNotificationAccess();
            Android.Util.Log.Warn(nameof(MediaPlayback), $"Android rejected the playback action: {exception.Message}");
        }
    }

    private void Refresh() => Refresh(false);

    private void Refresh(bool metadataChanged)
    {
        permissions.RefreshNotificationAccess();
        if (observer is null)
        {
            return;
        }

        // Android orders sessions by priority. Only use a paused player if none is playing.
        Selection? paused = null;
        foreach (var controller in observer.Controllers)
        {
            using var state = controller.PlaybackState;
            if (state is null)
            {
                continue;
            }
            var now = SystemClock.ElapsedRealtime();
            var sample = state.LastPositionUpdateTime;
            long? age = sample > 0 && sample <= now ? now - sample : null;
            if (state.State == PlaybackStateCode.Playing)
            {
                if (ReadTrack(controller, state, age, metadataChanged) is { } playing)
                {
                    Publish(playing);
                    return;
                }
            }
            else if (paused is null && state.State == PlaybackStateCode.Paused &&
                     age < PauseGraceMs && (state.Actions & PlayActions) != 0)
            {
                paused = ReadTrack(controller, state, age, metadataChanged);
            }
        }
        Publish(paused);
    }

    private void Publish(Selection? next)
    {
        // Android does not send an event when the pause grace period expires.
        handler.RemoveCallbacks(Refresh);
        if (next?.PauseRemainingMs is { } remaining)
        {
            handler.PostDelayed(Refresh, remaining);
        }
        var previous = Current;
        selected = next;
        if (previous != Current)
        {
            OnPropertyChanged(nameof(Current));
        }
    }

    private sealed record Selection(MediaController Controller, string? MediaId, NowPlayingTrack Track, long? PauseRemainingMs);

    private Selection? ReadTrack(MediaController controller, PlaybackState state, long? age, bool metadataChanged)
    {
        using var metadata = controller.Metadata;
        var title = metadata?.GetString(MediaMetadata.MetadataKeyTitle) ?? metadata?.GetString(MediaMetadata.MetadataKeyDisplayTitle);
        if (metadata is null || string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        var artist = metadata.GetString(MediaMetadata.MetadataKeyArtist) ?? metadata.GetString(MediaMetadata.MetadataKeyAlbumArtist);
        var mediaId = metadata.GetString(MediaMetadata.MetadataKeyMediaId);
        var previous = selected is { } last && last.Controller == controller && last.MediaId == mediaId &&
            last.Track.Title == title && last.Track.Artist == artist ? last.Track : null;
        var artwork = previous is null || metadataChanged ? ReadArtwork(metadata) : previous.Artwork;
        var playing = state.State == PlaybackStateCode.Playing;
        var controls = Controls(state.Actions, playing, previous?.Controls ?? []);
        var duration = metadata.GetLong(MediaMetadata.MetadataKeyDuration);
        var speed = playing && float.IsFinite(state.PlaybackSpeed) ? state.PlaybackSpeed : 0;
        var progress = duration > 0 && state.Position >= 0 && age is { } elapsed
            ? new PlaybackProgress(Math.Min(state.Position, duration), duration, speed, System.Environment.TickCount64 - elapsed)
            : null;
        var track = new NowPlayingTrack(title, artist, progress, ReadPlayerApp(controller), controls, artwork);
        return new(controller, mediaId, track, playing ? null : PauseGraceMs - age);
    }

    private static ImmutableArray<NowPlayingControl> Controls(long actions, bool playing, ImmutableArray<NowPlayingControl> previous)
    {
        var kinds = new List<NowPlayingControlKind>(3);
        if ((actions & PlaybackState.ActionSkipToPrevious) != 0)
        {
            kinds.Add(NowPlayingControlKind.Previous);
        }
        var toggle = playing ? PlaybackState.ActionPause | PlaybackState.ActionPlayPause : PlayActions;
        if ((actions & toggle) != 0)
        {
            kinds.Add(playing ? NowPlayingControlKind.Pause : NowPlayingControlKind.Play);
        }
        if ((actions & PlaybackState.ActionSkipToNext) != 0)
        {
            kinds.Add(NowPlayingControlKind.Next);
        }
        return kinds.SequenceEqual(previous.Select(control => control.Kind))
            ? previous : [.. kinds.Select(kind => new NowPlayingControl(kind))];
    }

    private static Avalonia.Media.Imaging.Bitmap? ReadArtwork(MediaMetadata metadata)
    {
        var bitmap = metadata.GetBitmap(MediaMetadata.MetadataKeyArt)
            ?? metadata.GetBitmap(MediaMetadata.MetadataKeyAlbumArt)
            ?? metadata.GetBitmap(MediaMetadata.MetadataKeyDisplayIcon);
        if (bitmap is null || bitmap.IsRecycled || bitmap.Width <= 0 || bitmap.Height <= 0)
        {
            return null;
        }

        try
        {
            var scale = Math.Min(1, 256d / Math.Max(bitmap.Width, bitmap.Height));
            using var scaled = Bitmap.CreateScaledBitmap(bitmap, Math.Max(1, (int)(bitmap.Width * scale)),
                Math.Max(1, (int)(bitmap.Height * scale)), true);
            using var readable = scaled?.Copy(Bitmap.Config.Argb8888!, false);
            return readable is null ? null : AndroidImage.Copy(readable);
        }
        catch (Java.Lang.RuntimeException)
        {
            return null;
        }
    }

    private MediaPlayerIdentity? ReadPlayerApp(MediaController controller)
    {
        if (controller.PackageName is not { Length: > 0 } packageName)
        {
            return null;
        }

        // The session activity identifies the player's profile but is not itself a launch target.
        using var activity = controller.SessionActivity;
        var profile = activity?.CreatorPackage == packageName ? activity.CreatorUserHandle : null;
        return new(packageName, profile is null ? null : users.GetSerialNumberForUser(profile));
    }

    // One callback observes all players for a single Home activation.
    private sealed class Observer(MediaPlayback owner, MediaSessionManager service)
        : MediaController.Callback, MediaSessionManager.IOnActiveSessionsChangedListener
    {
        internal MediaController[] Controllers { get; private set; } = [];

        internal void Start(Permissions permissions)
        {
            using var component = permissions.CreateListenerComponent();
            try
            {
                service.AddOnActiveSessionsChangedListener(this, component, owner.handler);
                OnActiveSessionsChanged(service.GetActiveSessions(component));
            }
            catch (Java.Lang.SecurityException)
            {
                owner.SetActive(false);
                permissions.RefreshNotificationAccess();
            }
        }

        internal void Stop()
        {
            service.RemoveOnActiveSessionsChangedListener(this);
            Detach();
            Dispose();
        }

        private void Detach()
        {
            foreach (var controller in Controllers)
            {
                controller.UnregisterCallback(this);
            }
        }

        public void OnActiveSessionsChanged(IList<MediaController>? controllers)
        {
            if (owner.observer != this)
            {
                return;
            }
            Detach();
            Controllers = controllers?.ToArray() ?? [];
            foreach (var controller in Controllers)
            {
                controller.RegisterCallback(this, owner.handler);
            }
            owner.Refresh(true);
        }

        public override void OnPlaybackStateChanged(PlaybackState? state) => owner.Refresh();
        public override void OnMetadataChanged(MediaMetadata? metadata) => owner.Refresh(true);
        public override void OnSessionDestroyed() => owner.Refresh();
    }
}
