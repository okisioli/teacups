using Okisioli.Teacups.Media.Abstractions;

namespace Okisioli.Teacups.Media;

/// <inheritdoc />
public sealed class FfmpegAudioExtractor : IAudioExtractor
{
    /// <inheritdoc />
    public async Task<string> ExtractAudioAsync(string inputPath, string outputPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(inputPath);
        if (!File.Exists(inputPath))
            throw new FileNotFoundException("Input media file not found", inputPath);

        inputPath = Path.GetFullPath(inputPath);
        outputPath = Path.GetFullPath(outputPath);
        if (string.Equals(inputPath, outputPath, OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new ArgumentException("The audio destination must differ from the input file.", nameof(outputPath));

        // FFmpeg can prompt when the destination already exists.
        if (File.Exists(outputPath))
            File.Delete(outputPath);

        await MediaProcess.RunAsync("ffmpeg", Path.GetDirectoryName(inputPath)!,
            ["-i", inputPath, "-vn", "-acodec", "copy", outputPath]);

        if (!File.Exists(outputPath))
            throw new InvalidOperationException("Audio extraction completed but output file was not created.");

        return outputPath;
    }
}
