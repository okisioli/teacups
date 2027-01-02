using System.Drawing;
using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;
using VlcEngine = LibVLCSharp.Shared.LibVLC;
using VlcMedia = LibVLCSharp.Shared.Media;
using VlcLogLevel = LibVLCSharp.Shared.LogLevel;

using Okisioli.Teacups.Media.Playback;

namespace Okisioli.Teacups.Media.Playback.Engines.LibVLC;

/// <summary>Adapts LibVLCSharp to the Teacups video playback contracts.</summary>
public class VlcPlayerWrapper : NotifyPlayerBase
{
    // The engine is shared for the process lifetime. Each wrapper owns one native media player.
    private static readonly VlcEngine libVlc = new();

    private readonly ILogger<VlcPlayerWrapper>? logger;
    private readonly ILogger<VlcEngine>? vlcLogger;

    private Action? detachPlaybackEvents;

    /// <summary>Gets the player for attachment to an application-provided video view.</summary>
    /// <remarks>The wrapper owns this player. Detach the view before disposing the wrapper.</remarks>
    public MediaPlayer MediaPlayer { get; } = new(libVlc);

    private VideoTrack? VideoTrack
    {
        get
        {
            using var media = MediaPlayer.Media;
            return media?.Tracks.FirstOrDefault(track => track.TrackType == TrackType.Video).Data.Video;
        }
    }

    /// <summary>Creates a player using the consuming application's native LibVLC runtime.</summary>
    public VlcPlayerWrapper(ILoggerFactory? loggerFactory = null) : base(loggerFactory)
    {
        logger = loggerFactory?.CreateLogger<VlcPlayerWrapper>();
        vlcLogger = loggerFactory?.CreateLogger<VlcEngine>();

        if (vlcLogger is not null)
            libVlc.Log += LibVlc_Log;
    }

    protected override async Task<OpenedPlayback> OnLoadAsync(string source, long version, CancellationToken cancellationToken)
    {
        try
        {
            CloseMedia();
            cancellationToken.ThrowIfCancellationRequested();

            // LibVLC has separate constructors for paths and locations. Neither requires a preflight.
            using var media = !Path.IsPathRooted(source) && Uri.TryCreate(source, UriKind.Absolute, out var location)
                ? new VlcMedia(libVlc, location)
                : new VlcMedia(libVlc, source, FromType.FromPath);
            detachPlaybackEvents = SubscribeToPlayback(version);
            return await OpenPausedAsync(media, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is VLCException or ArgumentException)
        {
            throw new IOException("LibVLC could not open the media source.", ex);
        }
    }

    private async Task<OpenedPlayback> OpenPausedAsync(VlcMedia media, CancellationToken cancellationToken)
    {
        var playing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var opened = false;

        MediaPlayer.Playing += OnPlaying;
        MediaPlayer.Paused += OnPaused;
        MediaPlayer.EncounteredError += OnOpenFailed;
        MediaPlayer.Stopped += OnOpenFailed;
        MediaPlayer.EndReached += OnOpenFailed;
        try
        {
            if (!MediaPlayer.Play(media) || !await playing.Task.WaitAsync(cancellationToken).ConfigureAwait(false))
                throw new IOException("LibVLC could not start playback of the media source.");

            cancellationToken.ThrowIfCancellationRequested();
            MediaPlayer.SetPause(true);
            if (!await paused.Task.WaitAsync(cancellationToken).ConfigureAwait(false))
                throw new IOException("LibVLC stopped before the media source was ready.");

            if (MediaPlayer.IsSeekable)
                MediaPlayer.SeekTo(TimeSpan.Zero);

            var snapshot = new OpenedPlayback(Math.Max(MediaPlayer.Time, 0), Math.Max(MediaPlayer.Length, 0), MediaPlayer.IsSeekable);
            cancellationToken.ThrowIfCancellationRequested();
            opened = true;
            return snapshot;
        }
        finally
        {
            MediaPlayer.Playing -= OnPlaying;
            MediaPlayer.Paused -= OnPaused;
            MediaPlayer.EncounteredError -= OnOpenFailed;
            MediaPlayer.Stopped -= OnOpenFailed;
            MediaPlayer.EndReached -= OnOpenFailed;
            if (!opened)
                CloseMedia();
        }

        void OnPlaying(object? sender, EventArgs args) => playing.TrySetResult(true);
        void OnPaused(object? sender, EventArgs args) => paused.TrySetResult(true);

        void OnOpenFailed(object? sender, EventArgs args)
        {
            playing.TrySetResult(false);
            paused.TrySetResult(false);
        }
    }

    private Action SubscribeToPlayback(long version)
    {
        var seekable = false;
        MediaPlayer.Playing += OnPlaying;
        MediaPlayer.Paused += OnPaused;
        MediaPlayer.Stopped += OnStopped;
        MediaPlayer.EndReached += OnEnded;
        MediaPlayer.EncounteredError += OnError;
        MediaPlayer.TimeChanged += OnTimeChanged;
        MediaPlayer.LengthChanged += OnLengthChanged;
        MediaPlayer.SeekableChanged += OnSeekableChanged;

        return () =>
        {
            MediaPlayer.Playing -= OnPlaying;
            MediaPlayer.Paused -= OnPaused;
            MediaPlayer.Stopped -= OnStopped;
            MediaPlayer.EndReached -= OnEnded;
            MediaPlayer.EncounteredError -= OnError;
            MediaPlayer.TimeChanged -= OnTimeChanged;
            MediaPlayer.LengthChanged -= OnLengthChanged;
            MediaPlayer.SeekableChanged -= OnSeekableChanged;
        };

        void OnPlaying(object? sender, EventArgs args)
        {
            if (State == PlaybackState.Ended)
                UpdatePlayback(version, PlaybackState.Playing, time: 0, canSeek: Volatile.Read(ref seekable));
            else
                UpdatePlayback(version, PlaybackState.Playing);
        }
        void OnPaused(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Paused);
        void OnStopped(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Stopped, canSeek: false);
        void OnEnded(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Ended);
        void OnError(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Failed);
        void OnTimeChanged(object? sender, MediaPlayerTimeChangedEventArgs args) => UpdatePlayback(version, time: args.Time);
        void OnLengthChanged(object? sender, MediaPlayerLengthChangedEventArgs args) => UpdatePlayback(version, duration: args.Length);
        void OnSeekableChanged(object? sender, MediaPlayerSeekableChangedEventArgs args)
        {
            var supported = args.Seekable != 0;
            Volatile.Write(ref seekable, supported);
            UpdatePlayback(version, canSeek: supported);
        }
    }

    protected override void OnPlay()
    {
        // LibVLC retains the ended input until it is stopped. The assigned media remains loaded.
        if (State == PlaybackState.Ended)
            MediaPlayer.Stop();

        MediaPlayer.Play();
    }

    protected override void OnPause()
    {
        MediaPlayer.SetPause(true);
    }

    protected override void OnSeek(long version, long time)
    {
        MediaPlayer.SeekTo(TimeSpan.FromMilliseconds(time));
        // LibVLC can update its clock without sending a time event while paused.
        if (MediaPlayer.State == VLCState.Paused)
            UpdatePlayback(version, time: MediaPlayer.Time);
    }

    /// <inheritdoc />
    public override void SetCrop(Point origin, Size size) => WithLoadedPlayer(() =>
    {
        if (VideoTrack is not { } track)
            return;

        if (origin.X < 0 || origin.Y < 0 || size.Width <= 0 || size.Height <= 0
            || (long)origin.X + size.Width > track.Width
            || (long)origin.Y + size.Height > track.Height)
        {
            logger?.LogDebug("Tried cropping beyond edges; aborting");
            return;
        }

        MediaPlayer.CropGeometry = $"{size.Width}x{size.Height}+{origin.X}+{origin.Y}";
    });

    private void LibVlc_Log(object? sender, LogEventArgs args)
    {
        if (!IsDisposed && args.Level >= VlcLogLevel.Error)
        {
            vlcLogger?.Log(MapLogLevel(args.Level), args.Message);
        }

        LogLevel MapLogLevel(VlcLogLevel vlcLevel)
        {
            return vlcLevel switch
            {
                VlcLogLevel.Debug => LogLevel.Debug,
                VlcLogLevel.Notice => LogLevel.Information,
                VlcLogLevel.Warning => LogLevel.Warning,
                _ => LogLevel.Error
            };
        }
    }

    protected override void CloseMedia()
    {
        detachPlaybackEvents?.Invoke();
        detachPlaybackEvents = null;
        MediaPlayer.Stop();
        MediaPlayer.Media = null;
    }

    /// <inheritdoc />
    protected override void DisposePlayer()
    {
        libVlc.Log -= LibVlc_Log;
        try
        {
            CloseMedia();
        }
        finally
        {
            MediaPlayer.Dispose();
        }
    }
}
