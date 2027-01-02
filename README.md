# Teacups

A collection of small **.NET libraries for various functionality I kept re-writing over the years**.

Even though an agent could roll any of these in seconds, I don't want to keep prompting for the same things (DRY 2.0), and prefer to grow and maintain my own, version-controlled, evolving set of narrow-focused helpers and tools.

👉 A sibling repository, focused on **helpers and controls for UI frameworks**, can be found at [Teacups UI](https://github.com/okisioli/teacups-ui).

## Packages

👉 [Check out the Wiki](https://github.com/okisioli/teacups/wiki/Home#packages) for relevant **getting started guides** plus an up-to-date list of all packages.

### Highlights

#### 📽️ Low-effort video playback

A thin wrapper over [LibVLCSharp](github.com/videolan/libvlcsharp), ironing out its quirks and simplifying developer-facing **playback APIs**, plus a growing collection of naerow-focused **media download and simple processing** utilities. Read more at [the Wiki](https://github.com/okisioli/teacups/wiki/Media).

```csharp
await using IVideoPlayer player = new VlcPlayerWrapper();
await player.LoadAsync("video.mp4");
player.Play();
```

#### 🤖 Convenient startup prompt loading

A nice way to [load AI prompts](https://github.com/okisioli/teacups/wiki/Prompts) kind of like we load resources, wire them up during our DI bootstrap, and reference them at runtime.

```csharp
builder.Services.AddPrompts(prompts => prompts
    .WithPrompt("Prompts/translation.md")
    .WithPrompt("Prompts/editorial-review.md", key: "review"),
    assembly: typeof(Program).Assembly);
```

#### 🔗 Auth and connection

Simple APIs for signing in, and/or connecting with, services like:
- [Supabase](https://supabase.com/)
- GitHub
- Spotify

#### ⚒️ Templates

Tiny [templates](https://github.com/okisioli/teacups/wiki/Templates) for `dotnet new`, currently containing:
- A minimal template for a general-purpose .NET library
- A few templates that **effortlessly add logging** for apps targeting **different platforms**, by including required dependencies and an opinionated, yet configurable NLog config file
