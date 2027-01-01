# Teacups Media Processing

Install `Okisioli.Teacups.Media.Processing` and make `ffmpeg` available on the calling application's `PATH`.

To extract an audio stream without re-encoding, supply a separate output path.

```csharp
using Okisioli.Teacups.Media.Processing;

IAudioExtractor extractor = new FfmpegAudioExtractor();
string audioPath = await extractor.ExtractAudioAsync("input.mp4", "audio.mp4");
```

SRT-to-WebVTT conversion is available in `Okisioli.Teacups.Media.Processing.Subtitles`.
