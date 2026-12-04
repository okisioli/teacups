using Okisioli.Teacups.Media.Abstractions;

namespace Okisioli.Teacups.Media;

/// <inheritdoc />
public sealed class FfmpegSubtitleConverter : ISubtitleConverter
{
    /// <inheritdoc />
    public async Task<bool> ConvertSrtToWebVttAsync(string inputPath, string outputPath)
    {
        inputPath = Path.GetFullPath(inputPath);
        outputPath = Path.GetFullPath(outputPath);
        string workingDirectory = Path.GetDirectoryName(inputPath)!;
        string inputArgument = Path.GetRelativePath(workingDirectory, inputPath);
        string outputArgument = Path.GetRelativePath(workingDirectory, outputPath);

        try
        {
            await MediaProcess.RunAsync("ffmpeg", workingDirectory, $"-i {inputArgument} {outputArgument}");
            return true;
        }
        catch (Exception exception)
        {
            Console.WriteLine($"Error converting subtitles: {exception}");
            return false;
        }
    }
}
