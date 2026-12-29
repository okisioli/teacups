using LibVLCSharp.Shared;

using Okisioli.Teacups.Media.Core;

namespace Okisioli.Teacups.Media.LibVLC;

/// <summary>Provides access to the LibVLCSharp player owned by a VLC wrapper.</summary>
public class VlcNativePlayerProvider : INativePlayerProvider<MediaPlayer>
{
    /// <inheritdoc />
    public MediaPlayer GetNativePlayer(IVideoPlayer videoPlayer)
    {
        if (videoPlayer is not VlcPlayerWrapper vlcPlayer)
        {
            throw new ArgumentException("Invalid player type.");
        }

        return vlcPlayer.MediaPlayer;
    }
}
