using System.ComponentModel;

namespace Okisioli.Teacups.Media.Playback;

/// <summary>A video player that reports changes to its playback properties.</summary>
public interface INotifyPlayer : IVideoPlayer, INotifyPropertyChanged
{
}
