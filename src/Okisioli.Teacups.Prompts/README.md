# Okisioli.Teacups.Prompts

Load version-controlled Markdown prompts at startup and inject `IPromptProvider` wherever you need the original text.

Keep the Markdown files in the consuming project and embed them in its assembly. In the consuming `.csproj`, replace any entries that copy these prompts to the build or publish directories with embedded resources.

```xml
<ItemGroup>
  <EmbeddedResource Include="Prompts/translation.md" LogicalName="Prompts/translation.md" />
  <EmbeddedResource Include="Prompts/editorial-review.md" LogicalName="Prompts/editorial-review.md" />
</ItemGroup>
```

In the consuming app's `Program.cs`, register each prompt using its exact `LogicalName`.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Okisioli.Teacups.Prompts;

builder.Services.AddPrompts(prompts => prompts
    .WithEmbeddedPrompt(typeof(Program).Assembly, "Prompts/translation.md")
    .WithEmbeddedPrompt(typeof(Program).Assembly, "Prompts/editorial-review.md", key: "review"));
```

Call `promptProvider.Get("translation")` or `promptProvider.Get("review")` to retrieve the text. Keys are case-insensitive. Missing resources and duplicate keys surface during startup. Embedded prompts can be extracted by anyone with access to the assembly.

For prompts supplied as runtime files, use `WithPrompt` and deploy those files alongside the app. Relative paths resolve from the configured content root, which defaults to the application's base directory.
