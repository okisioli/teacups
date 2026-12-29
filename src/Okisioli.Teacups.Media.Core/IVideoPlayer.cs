using System.ComponentModel;
using System.Drawing;

namespace Okisioli.Teacups.Media.Core;

/// <summary>Controls playback of a local video file.</summary>
public interface IVideoPlayer : IDisposable
{
    /// <summary>Gets whether a file has been loaded successfully.</summary>
    bool IsMediaLoaded { get; }
    /// <summary>Gets the loaded media duration in milliseconds.</summary>
    long CurrentMediaDuration { get; }
    /// <summary>Gets or sets the playback position in milliseconds.</summary>
    long CurrentTime { get; set; }
    /// <summary>Gets the wrapper's current playing state.</summary>
    bool IsPlaying { get; }

    // TODO make async
    /// <summary>Loads a local file synchronously and prepares it for playback.</summary>
    void Load(string file);
    /// <summary>Starts or resumes playback of the loaded file.</summary>
    void Play();
    /// <summary>Pauses playback if it is active.</summary>
    void Pause();

    /// <summary>Sets the crop origin and size in video pixels.</summary>
    void SetCrop(Point origin, Size size);

    /// <summary>Occurs when playback reaches the end of the media.</summary>
    event EventHandler MediaEndReached;
}
