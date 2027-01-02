namespace Okisioli.Teacups.Media.Downloads;

/// <summary>Downloads a single video from a URL.</summary>
public interface IVideoDownloader
{
    /// <summary>Downloads a video using yt-dlp's default format selection, optionally converting to MP4.</summary>
    /// <param name="url">The video URL.</param>
    /// <param name="outputPath">Destination path without an extension, or with an extension that is replaced by the final format.</param>
    /// <param name="progress">Optional download percentage updates for this operation.</param>
    /// <param name="forceMp4">Whether to convert the downloaded video to MP4 if needed. Defaults to false.</param>
    /// <returns>The absolute path of the final file, including its actual extension, or <see langword="null"/> if the download fails.</returns>
    Task<string?> DownloadVideoAsync(string url, string outputPath, IProgress<double>? progress = null, bool forceMp4 = false);
}
