namespace Okisioli.Teacups.Media.Processing.Subtitles;

/// <summary>Converts local SubRip subtitles to WebVTT.</summary>
public interface ISubtitleConverter
{
    /// <summary>Writes WebVTT to <paramref name="outputPath"/> and retains the source file.</summary>
    /// <param name="inputPath">Path to the source SRT file.</param>
    /// <param name="outputPath">Path to the destination VTT file.</param>
    /// <returns><see langword="true"/> if conversion succeeds, otherwise <see langword="false"/>.</returns>
    Task<bool> ConvertSrtToWebVttAsync(string inputPath, string outputPath);
}
