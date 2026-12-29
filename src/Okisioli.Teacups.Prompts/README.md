# Teacups.Prompts

Load version-controlled Markdown prompts at startup and inject `IPromptProvider` wherever you need the original text.

## Usage

### Set up

Keep the Markdown files in the consuming project and embed them in its assembly.

```xml
<ItemGroup>
  <EmbeddedResource Include="Prompts/*.md"
                    LogicalName="Prompts/%(Filename)%(Extension)" />
</ItemGroup>
```

In the consuming app's `Program.cs` (or wherever your services setup logic lives), pass the assembly containing the prompts to `AddPrompts` and register each prompt using its exact `LogicalName`.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Okisioli.Teacups.Prompts;

builder.Services.AddPrompts(prompts => prompts
    .WithPrompt("Prompts/translation.md")
    .WithPrompt("Prompts/editorial-review.md", key: "review"),
    assembly: typeof(Program).Assembly);
```

### Getting the prompts

```csharp
public class MyClass() 
{
   public MyClass(IPromptProvider promptProvider)
   {
     var translationPrompt = promptProvider.Get("translation");
     var reviewPrompt = promptProvider.Get("review");
     // ...
   } 
}
```

- Missing resources and duplicate keys surface during startup
- Keys are case-insensitive
