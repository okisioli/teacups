using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Okisioli.Teacups.Media.Downloads;

/// <inheritdoc />
public sealed class YtDlpVideoDownloader : IVideoDownloader
{
    private const string OutputMarker = "teacups-output:";
    private static readonly Regex ProgressPattern = new(
        @"\[download\]\s+(?<percent>\d+(?:\.\d+)?)%", RegexOptions.Compiled);

    /// <inheritdoc />
    public async Task<string?> DownloadVideoAsync(string url, string outputPath, IProgress<double>? progress = null, bool forceMp4 = false)
    {
        outputPath = Path.GetFullPath(outputPath);
        string workingDirectory = Path.GetDirectoryName(outputPath)!;
        Directory.CreateDirectory(workingDirectory);
        string outputName = Path.GetFileNameWithoutExtension(outputPath).Replace("%", "%%");
        string? finalPath = null;

        var arguments = new List<string>
        {
            "--no-playlist", "--no-simulate",
            "--progress", "--newline",
            "--print", $"after_move:{OutputMarker}%(filepath)j",
            "-o", $"{outputName}.%(ext)s"
        };
        if (forceMp4)
            arguments.AddRange(["--recode-video", "mp4"]);
        arguments.AddRange(["--", url]);

        try
        {
            await MediaProcess.RunAsync("yt-dlp", workingDirectory, [.. arguments],
                onOutput: HandleOutput,
                onError: message => Console.WriteLine($"ERROR while downloading: {message}"));

            if (finalPath is null)
                return null;

            string actualPath = Path.GetFullPath(finalPath, workingDirectory);
            return File.Exists(actualPath) ? actualPath : null;
        }
        catch (Exception)
        {
            return null;
        }

        void HandleOutput(string message)
        {
            if (message.StartsWith(OutputMarker, StringComparison.Ordinal))
            {
                try
                {
                    finalPath = JsonSerializer.Deserialize<string>(message[OutputMarker.Length..]);
                }
                catch (JsonException)
                {
                    // Ignore malformed output rather than guessing the final file name.
                }
                return;
            }

            if (progress is null)
                return;

            Match match = ProgressPattern.Match(message);
            if (match.Success)
                progress.Report(double.Parse(match.Groups["percent"].Value, CultureInfo.InvariantCulture));
        }
    }
}
