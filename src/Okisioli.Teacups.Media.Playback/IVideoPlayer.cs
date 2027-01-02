using System.Drawing;

namespace Okisioli.Teacups.Media.Playback;

/// <summary>Controls playback of video from a local path or media URL.</summary>
public interface IVideoPlayer : IDisposable, IAsyncDisposable
{
    /// <summary>Gets whether a source has been loaded successfully.</summary>
    bool IsMediaLoaded { get; }
    /// <summary>Gets the loaded media duration in milliseconds, or zero when it is unknown.</summary>
    long CurrentMediaDuration { get; }
    /// <summary>Gets the elapsed playback time or requests a seek in milliseconds.</summary>
    /// <remarks>Seeking is available when <see cref="CanSeek"/> is true.</remarks>
    long CurrentTime { get; set; }
    /// <summary>Gets whether the player is playing.</summary>
    bool IsPlaying { get; }
    /// <summary>Gets the state reported by the playback engine.</summary>
    PlaybackState State { get; }
    /// <summary>Gets whether the current source supports seeking.</summary>
    bool CanSeek { get; }

    /// <summary>Loads a local path or media URL and prepares it for playback.</summary>
    /// <param name="source">The local path or media URL to open.</param>
    /// <exception cref="ArgumentException">The source is blank.</exception>
    /// <exception cref="IOException">The playback engine could not open the source.</exception>
    /// <exception cref="TimeoutException">The open exceeded the playback engine's deadline.</exception>
    void Load(string source);

    /// <summary>Asynchronously loads a local path or media URL and prepares it for playback.</summary>
    /// <param name="source">The local path or media URL to open.</param>
    /// <param name="cancellationToken">Cancels the open operation.</param>
    /// <exception cref="ArgumentException">The source is blank.</exception>
    /// <exception cref="IOException">The playback engine could not open the source.</exception>
    /// <exception cref="TimeoutException">The open exceeded the playback engine's deadline.</exception>
    /// <exception cref="OperationCanceledException">The open was canceled or superseded by a newer open.</exception>
    /// <remarks>A newer open cancels an earlier pending open. A failed open leaves the player unloaded once it has started.</remarks>
    Task LoadAsync(string source, CancellationToken cancellationToken = default);

    /// <summary>Starts or resumes playback of the loaded source.</summary>
    void Play();
    /// <summary>Pauses playback if it is active.</summary>
    void Pause();

    /// <summary>Sets the crop origin and size in video pixels.</summary>
    void SetCrop(Point origin, Size size);

    /// <summary>Occurs when playback reaches the end of the media.</summary>
    event EventHandler MediaEndReached;
}
