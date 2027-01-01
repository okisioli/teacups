# Teacups

A collection of small **.NET libraries for various functionality I kept re-writing over the years**.

Even though an agent could roll any of these in seconds, I don't want to keep prompting for the same things (DRY 2.0), and prefer to grow and maintain my own, version-controlled, evolving set of narrow-focused helpers and tools.

👉 A sibling repository, focused on helpers and controls for UI frameworks, can be found at [Teacups UI](https://github.com/okisioli/teacups-ui).

## Packages

The [full package list](https://github.com/okisioli/teacups/wiki/Home#packages) is available in the wiki. Following are a few honourable mentions.

### Highlights

#### 📽️ Low-effort video playback

A thin wrapper over [LibVLCSharp](github.com/videolan/libvlcsharp), ironing out its quirks and simplifying developer-facing APIs, plus a growing collection of naerow-focused **media download and simple processing** utilities.

```csharp
await using IVideoPlayer player = new VlcPlayerWrapper();
await player.LoadAsync("video.mp4");
player.Play();
```

#### 🤖 Convenient startup prompt loading

A nice way to load AI prompts kind of like we load resources, wire them up during our DI bootstrap, and reference them at runtime.

```csharp
builder.Services.AddPrompts(prompts => prompts
    .WithPrompt("Prompts/translation.md")
    .WithPrompt("Prompts/editorial-review.md", key: "review"),
    assembly: typeof(Program).Assembly);
```

#### 🔗 Auth and connection

Simple APIs for signing in, and/or connecting with, services like
- Supabase
- GitHub
- Spotify

### Templates

A template package meant to host useful minimal templates for .NET projects.

```sh
dotnet new install Okisioli.Teacups.Templates
dotnet new teacups-lib -n MyLibrary
```
