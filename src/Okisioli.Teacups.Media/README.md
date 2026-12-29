# Teacups Media

Install `Okisioli.Teacups.Media` to use the FFmpeg and yt-dlp implementations. Install `Okisioli.Teacups.Media.Abstractions` if your project only needs the interfaces.

Use .NET 10. Install `ffmpeg` and `yt-dlp` and make them available on the calling application's `PATH`. FFmpeg handles audio extraction and subtitle conversion. yt-dlp uses FFmpeg when merging or recoding downloads. The NuGet packages contain the .NET libraries.

Pass an output path for the operation. For example, copy audio from an MP4 without re-encoding it.

```csharp
using Okisioli.Teacups.Media;
using Okisioli.Teacups.Media.Abstractions;

IAudioExtractor extractor = new FfmpegAudioExtractor();
string audioPath = await extractor.ExtractAudioAsync("input.mp4", "audio.mp4");
```
