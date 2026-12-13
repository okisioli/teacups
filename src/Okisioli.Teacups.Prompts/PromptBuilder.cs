using System.Reflection;

namespace Okisioli.Teacups.Prompts;

/// <summary>Registers Markdown prompts for startup loading.</summary>
public sealed class PromptBuilder
{
    private readonly Assembly assembly;
    private readonly Dictionary<string, string> resourceNames = new(StringComparer.OrdinalIgnoreCase);

    internal PromptBuilder(Assembly assembly)
    {
        this.assembly = assembly;
    }

    /// <summary>Adds a Markdown resource embedded in an assembly to load as prompt text.</summary>
    /// <param name="resourceName">The exact, case-sensitive manifest resource name, such as the project's <c>LogicalName</c>.</param>
    /// <param name="key">The lookup key. Uses the filename portion of the resource name without its extension when null.</param>
    /// <returns>This builder, for chaining registrations.</returns>
    /// <exception cref="ArgumentException">The resource name or effective key is empty or whitespace.</exception>
    /// <exception cref="InvalidOperationException">The effective key is already registered, ignoring case.</exception>
    public PromptBuilder WithPrompt(string resourceName, string? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);
        key ??= Path.GetFileNameWithoutExtension(resourceName.Replace('\\', '/'));
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (!resourceNames.TryAdd(key, resourceName))
        {
            throw new InvalidOperationException($"Prompt key '{key}' is already registered for '{resourceNames[key]}'.");
        }

        return this;
    }

    internal IPromptProvider Load()
    {
        var prompts = new Dictionary<string, string>(resourceNames.Count, resourceNames.Comparer);
        foreach (var (key, resourceName) in resourceNames)
        {
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException(
                    $"Embedded prompt resource '{resourceName}' was not found in assembly '{assembly.FullName}'.", resourceName);
            using var reader = new StreamReader(stream);
            prompts.Add(key, reader.ReadToEnd());
        }

        return new FilePromptProvider(prompts);
    }
}
