# Okisioli.Teacups.Prompts

Load version-controlled Markdown prompts at startup and inject `IPromptProvider` wherever you need the original text.

Keep the Markdown files in the consuming project and embed them in its assembly. In the consuming `.csproj`, replace any entries that copy these prompts to the build or publish directories with embedded resources.

```xml
<ItemGroup>
  <EmbeddedResource Include="Prompts/translation.md" LogicalName="Prompts/translation.md" />
  <EmbeddedResource Include="Prompts/editorial-review.md" LogicalName="Prompts/editorial-review.md" />
</ItemGroup>
```

In the consuming app's `Program.cs`, pass the assembly containing the prompts to `AddPrompts` and register each prompt using its exact `LogicalName`.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Okisioli.Teacups.Prompts;

builder.Services.AddPrompts(prompts => prompts
    .WithPrompt("Prompts/translation.md")
    .WithPrompt("Prompts/editorial-review.md", key: "review"),
    assembly: typeof(Program).Assembly);
```

Call `promptProvider.Get("translation")` or `promptProvider.Get("review")` to retrieve the text. Keys are case-insensitive. Missing resources and duplicate keys surface during startup. Embedded prompts can be extracted by anyone with access to the assembly.
