using System.Globalization;
using System.Text.RegularExpressions;
using Okisioli.Teacups.Media.Abstractions;

namespace Okisioli.Teacups.Media;

/// <inheritdoc />
public sealed class YtDlpVideoDownloader : IVideoDownloader
{
    private static readonly Regex ProgressPattern = new(
        @"\[download\]\s+(?<percent>\d+(?:\.\d+)?)%", RegexOptions.Compiled);

    /// <inheritdoc />
    public async Task<string?> DownloadVideoAsync(string url, string outputPath, IProgress<double>? progress = null)
    {
        outputPath = Path.GetFullPath(outputPath);
        if (!string.Equals(Path.GetExtension(outputPath), ".mp4", StringComparison.Ordinal))
            throw new ArgumentException("The output path must use the .mp4 extension.", nameof(outputPath));

        string workingDirectory = Path.GetDirectoryName(outputPath)!;
        Directory.CreateDirectory(workingDirectory);
        string outputName = Path.GetFileNameWithoutExtension(outputPath).Replace("%", "%%");

        try
        {
            await MediaProcess.RunAsync("yt-dlp", workingDirectory,
                ["--no-playlist", "--recode-video", "mp4", "-o", $"{outputName}.%(ext)s", "--", url],
                onOutput: ReportProgress,
                onError: message => Console.WriteLine($"ERROR while downloading: {message}"));
        }
        catch (Exception)
        {
            return null;
        }

        return File.Exists(outputPath) ? outputPath : null;

        void ReportProgress(string message)
        {
            if (progress is null)
                return;

            Match match = ProgressPattern.Match(message);
            if (match.Success)
                progress.Report(double.Parse(match.Groups["percent"].Value, CultureInfo.InvariantCulture));
        }
    }
}
