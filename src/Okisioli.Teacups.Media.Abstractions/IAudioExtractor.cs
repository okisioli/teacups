namespace Okisioli.Teacups.Media.Abstractions;

/// <summary>Extracts audio from a local media file by copying the audio stream.</summary>
public interface IAudioExtractor
{
    /// <summary>Copies audio to <paramref name="outputPath"/> without re-encoding.</summary>
    /// <param name="inputPath">Path to the source media file.</param>
    /// <param name="outputPath">Path to the destination file. An existing destination is replaced.</param>
    /// <returns>The absolute path to the extracted audio.</returns>
    Task<string> ExtractAudioAsync(string inputPath, string outputPath);
}
