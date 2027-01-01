namespace Okisioli.Teacups.Media.Playback;

/// <summary>Provides the backend player owned by a playback wrapper.</summary>
public interface INativePlayerProvider<out TPlayer>
{
    /// <summary>Returns the backend player owned by the supplied playback wrapper.</summary>
    public TPlayer GetNativePlayer(IVideoPlayer videoPlayer);
}
