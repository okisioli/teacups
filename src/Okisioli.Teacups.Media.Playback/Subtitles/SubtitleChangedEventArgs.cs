namespace Okisioli.Teacups.Media.Playback.Subtitles;

public sealed class SubtitleChangedEventArgs(string? text) : EventArgs
{
    public string? Text { get; } = text;
}
