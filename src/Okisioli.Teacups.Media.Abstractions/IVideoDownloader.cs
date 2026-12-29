namespace Okisioli.Teacups.Media.Abstractions;

/// <summary>Downloads a single video from a URL as MP4.</summary>
public interface IVideoDownloader
{
    /// <summary>Downloads a video to <paramref name="outputPath"/>.</summary>
    /// <param name="url">The video URL.</param>
    /// <param name="outputPath">Path to the destination MP4 file.</param>
    /// <param name="progress">Optional download percentage updates for this operation.</param>
    /// <returns>The absolute output path, or <see langword="null"/> if the download fails.</returns>
    Task<string?> DownloadVideoAsync(string url, string outputPath, IProgress<double>? progress = null);
}
