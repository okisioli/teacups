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
    private OpenedSource? currentSource;

    private sealed record OpenedSource(string Location, long Version);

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
        MediaPlayer.EndReached += MediaPlayer_EndReached;
        MediaPlayer.EncounteredError += (_, _) =>
        {
            logger?.LogError("An unknown error occurred in VLC MediaPlayer during playback.");
        };
    }

    protected override long CurrentTimeImpl
    {
        get => IsMediaLoaded ? Math.Max(MediaPlayer.Time, 0) : 0;
        set => MediaPlayer.SeekTo(TimeSpan.FromMilliseconds(value));
    }

    protected override async Task<long> OnLoadAsync(string file, long version, CancellationToken cancellationToken)
    {
        try
        {
            Volatile.Write(ref currentSource, null);
            MediaPlayer.Stop();
            MediaPlayer.Media = null;
            cancellationToken.ThrowIfCancellationRequested();

            // LibVLC has separate constructors for paths and locations. Neither requires a preflight.
            using var media = !Path.IsPathRooted(file) && Uri.TryCreate(file, UriKind.Absolute, out var location)
                ? new VlcMedia(libVlc, location)
                : new VlcMedia(libVlc, file, FromType.FromPath);
            return await OpenPausedAsync(media, new OpenedSource(file, version), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is VLCException or ArgumentException)
        {
            throw new IOException("LibVLC could not open the media source.", ex);
        }
    }

    private async Task<long> OpenPausedAsync(VlcMedia media, OpenedSource source, CancellationToken cancellationToken)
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

            var duration = Math.Max(MediaPlayer.Length, 0);
            cancellationToken.ThrowIfCancellationRequested();
            Volatile.Write(ref currentSource, source);
            opened = true;
            return duration;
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

    protected override void OnPlay()
    {
        MediaPlayer.Play();
    }

    protected override void OnPause()
    {
        MediaPlayer.SetPause(true);
    }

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

    private void MediaPlayer_EndReached(object? sender, EventArgs e)
    {
        logger?.LogInformation("EndReached in MediaPlayer.");
        var source = Volatile.Read(ref currentSource);
        if (source is not null)
            _ = Task.Run(() => ReloadAfterEndAsync(source));
    }

    private async Task ReloadAfterEndAsync(OpenedSource source)
    {
        if (!IsMediaLoaded || !IsCurrentSource(source.Version))
            return;

        try
        {
            OnMediaEndReached();
            await ReloadAsync(source.Location, source.Version).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or ObjectDisposedException)
        {
            logger?.LogDebug(ex, "Could not reload media after playback ended.");
        }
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
        Volatile.Write(ref currentSource, null);
        MediaPlayer.EndReached -= MediaPlayer_EndReached;
        libVlc.Log -= LibVlc_Log;
        MediaPlayer.Dispose();
    }
}
