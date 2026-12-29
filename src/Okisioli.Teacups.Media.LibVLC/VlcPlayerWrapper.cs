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

    // TODO duration not working for remote files, however it's possible with FFprobe
    // ffprobe -v error -select_streams v:0 -show_entries stream=duration -of default=noprint_wrappers=1:nokey=1 input.mp4
    protected override long GetCurrentMediaDuration() => MediaPlayer.Media?.Duration ?? 0;

    protected override long CurrentTimeImpl
    {
        get
        {
            if (MediaPlayer.Media == null)
                return 0;
            if (MediaPlayer.Media.State == VLCState.Ended)
                return GetCurrentMediaDuration();
            return (long)(CurrentMediaDuration * Math.Max(MediaPlayer.Position, 0));
        }
        set => MediaPlayer.SeekTo(TimeSpan.FromMilliseconds(value)); // TODO test if no media loaded
    }

    protected override bool OnLoad(string file)
    {
        // NOTE: no need to call Dispose, MediaPlayer.Media setter
        // already disposes previous media, if any

        var media = new VlcMedia(libVlc, new Uri(file));
        media.Parse().Wait();
        logger?.LogDebug($"File successfully parsed.");

        var tcs = new TaskCompletionSource<bool>();
        MediaPlayer.Media = media;
        MediaPlayer.Media!.StateChanged += Media_StateChanged;
        MediaPlayer.Media!.StateChanged += OnOpeningFinished;

        // now we must force VLC to try start playing the file,
        // otherwise we can't show the first frame, only black screen
        MediaPlayer.Play();
        tcs.Task.Wait();
        logger?.LogDebug("Media finished loading and ready for playback.");
        MediaPlayer.Media!.StateChanged -= OnOpeningFinished;
        bool success = tcs.Task.Result;

        // TODO this weird hack allows us to seek to custom position right after load
        // without it, the following would not work:
        // player.Load(myFile)
        // player.CurrentPosition = 1000;
        Task.Delay(1).Wait();

        if (success)
        {
            // media's fully open and started playing;
            // let's pause and stay on the first frame
            MediaPlayer.SetPause(true); // note that Pause() does not work
            MediaPlayer.SeekTo(TimeSpan.Zero);
        }

        return success;

        void OnOpeningFinished(object? _, MediaStateChangedEventArgs args)
        {
            // TODO handle load error
            if (args.State == VLCState.Playing)
                tcs.TrySetResult(true);
            else if (args.State == VLCState.Error)
                tcs.TrySetResult(false);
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

    private void Media_StateChanged(object? sender, MediaStateChangedEventArgs e)
    {
        logger?.LogTrace($"Media state changed: {e.State}.");
    }

    private void MediaPlayer_EndReached(object? sender, EventArgs e)
    {
        logger?.LogInformation("EndReached in MediaPlayer.");

        ThreadPool.QueueUserWorkItem(_ =>
        {
            OnMediaEndReached();
            OnLoad(MediaPlayer.Media!.Mrl);
        });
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
    public override void Dispose()
    {
        // Enqueue Dispose on the ThreadPool to be safe;
        // otherwise, the application might hang if we end up
        // disposing from the wrong call stack, such as Media_EndReached

        MediaPlayer.Media?.Dispose();
        MediaPlayer.Dispose();
    }
}
