using System.Drawing;
using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;
using VlcEngine = LibVLCSharp.Shared.LibVLC;
using VlcMedia = LibVLCSharp.Shared.Media;
using VlcLogLevel = LibVLCSharp.Shared.LogLevel;

using Okisioli.Teacups.Media.Core;

namespace Okisioli.Teacups.Media.LibVLC;

/// <summary>Adapts LibVLCSharp to the Teacups video playback contracts.</summary>
public class VlcPlayerWrapper : NotifyPlayerBase
{
    private static VlcEngine libVlc = new();

    private readonly ILogger<VlcPlayerWrapper>? logger;
    private readonly ILogger<VlcEngine>? vlcLogger;

    private Point cropTopLeft;
    private Point cropBottomRight;
    private Action? detachPlaybackEvents;

    /// <summary>Gets the player for attachment to an application-provided video view.</summary>
    /// <remarks>The wrapper owns this player. Detach the view before disposing the wrapper.</remarks>
    public MediaPlayer MediaPlayer { get; } = new(libVlc);

    private VideoTrack? VideoTrack => MediaPlayer.Media?.Tracks
        .FirstOrDefault(t => t.TrackType == TrackType.Video).Data.Video;

    /// <summary>Creates a player using the consuming application's native LibVLC runtime.</summary>
    public VlcPlayerWrapper(ILoggerFactory? loggerFactory = null) : base(loggerFactory)
    {
        logger = loggerFactory?.CreateLogger<VlcPlayerWrapper>();
        vlcLogger = loggerFactory?.CreateLogger<VlcEngine>();

        libVlc.Log += LibVlc_Log;
        MediaPlayer.EncounteredError += (_, _) =>
        {
            logger?.LogError("An unknown error occurred in VLC MediaPlayer during playback.");
        };
    }

    protected override async Task<OpenedPlayback> OnLoadAsync(string file, long version, CancellationToken cancellationToken)
    {
        try
        {
            detachPlaybackEvents?.Invoke();
            detachPlaybackEvents = null;
            MediaPlayer.Stop();
            MediaPlayer.Media = null;
            cancellationToken.ThrowIfCancellationRequested();

            // LibVLC has separate constructors for paths and locations. Neither requires a preflight.
            using var media = !Path.IsPathRooted(file) && Uri.TryCreate(file, UriKind.Absolute, out var location)
                ? new VlcMedia(libVlc, location)
                : new VlcMedia(libVlc, file, FromType.FromPath);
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
            {
                detachPlaybackEvents?.Invoke();
                detachPlaybackEvents = null;
                MediaPlayer.Stop();
                MediaPlayer.Media = null;
            }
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
                UpdatePlayback(version, PlaybackState.Playing, time: 0, canSeek: MediaPlayer.IsSeekable);
            else
                UpdatePlayback(version, PlaybackState.Playing);
        }
        void OnPaused(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Paused);
        void OnStopped(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Stopped, canSeek: false);
        void OnEnded(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Ended);
        void OnError(object? sender, EventArgs args) => UpdatePlayback(version, PlaybackState.Failed);
        void OnTimeChanged(object? sender, MediaPlayerTimeChangedEventArgs args) => UpdatePlayback(version, time: args.Time);
        void OnLengthChanged(object? sender, MediaPlayerLengthChangedEventArgs args) => UpdatePlayback(version, duration: args.Length);
        void OnSeekableChanged(object? sender, MediaPlayerSeekableChangedEventArgs args) => UpdatePlayback(version, canSeek: args.Seekable != 0);
    }

    protected override void OnPlay()
    {
        MediaPlayer.Play();
    }

    protected override void OnPause()
    {
        MediaPlayer.SetPause(true);
    }

    protected override void OnSeek(long time) => MediaPlayer.SeekTo(TimeSpan.FromMilliseconds(time));

    /// <inheritdoc />
    public override void SetCrop(Point origin, Size size)
    {
        if (!VideoTrack.HasValue)
            return;

        if (origin.X + size.Width > VideoTrack.Value.Width
            || origin.Y + size.Height > VideoTrack.Value.Height)
        {
            logger?.LogDebug("Tried cropping beyond edges; aborting");
            return;
        }

        cropTopLeft = origin;
        cropBottomRight = new Point(size.Width + origin.X, size.Height + origin.Y);
        MediaPlayer.CropGeometry = $"{cropBottomRight.X}x{cropBottomRight.Y}+{cropTopLeft.X}+{cropTopLeft.Y}";
    }

    private void LibVlc_Log(object? sender, LogEventArgs args)
    {
        if (args.Level >= VlcLogVerbosity)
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

#if DEBUG
    private const VlcLogLevel VlcLogVerbosity = VlcLogLevel.Error;
#else
    private const VlcLogLevel VlcLogVerbosity = VlcLogLevel.Error;
#endif

    /// <inheritdoc />
    protected override void DisposePlayer()
    {
        detachPlaybackEvents?.Invoke();
        detachPlaybackEvents = null;
        libVlc.Log -= LibVlc_Log;
        MediaPlayer.Dispose();
    }
}
