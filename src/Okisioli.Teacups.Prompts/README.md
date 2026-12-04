# Okisioli.Teacups.Prompts

Load version-controlled Markdown prompts at startup and inject `IPromptProvider` wherever you need the original text.

Keep the files in the consuming project, for example under `Prompts/`. Register each file during startup. Pass the host's content root to resolve paths the same way as other application content.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Okisioli.Teacups.Prompts;

builder.Services.AddPrompts(prompts => prompts
    .WithPrompt("Prompts/translation.md")
    .WithPrompt("Prompts/editorial-review.md", key: "review"),
    contentRootPath: builder.Environment.ContentRootPath);

// In a service with an injected IPromptProvider:
var translationInstructions = promptProvider.Get("translation");
var reviewInstructions = promptProvider.Get("review");
```

The default key is the filename without its extension. Keys are case-insensitive. Registration loads and caches the files immediately so missing files and duplicate keys surface during startup.

In the consuming `.csproj`, copy the prompts to both the build and publish directories.

```xml
<ItemGroup>
  <None Update="Prompts/**/*.md"
        CopyToOutputDirectory="PreserveNewest"
        CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```
