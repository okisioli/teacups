namespace Okisioli.Teacups.Media.Playback;

/// <summary>Describes the current state of a video player.</summary>
public enum PlaybackState
{
    /// <summary>No media is loaded.</summary>
    Empty,
    /// <summary>The player is preparing a source.</summary>
    Opening,
    /// <summary>The media is loaded and paused.</summary>
    Paused,
    /// <summary>The media is playing.</summary>
    Playing,
    /// <summary>Playback has stopped.</summary>
    Stopped,
    /// <summary>The player reported an error.</summary>
    Failed,
    /// <summary>Playback reached the end of the source.</summary>
    Ended
}
