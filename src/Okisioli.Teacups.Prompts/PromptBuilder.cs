using System.Reflection;

namespace Okisioli.Teacups.Prompts;

/// <summary>Registers Markdown prompts for startup loading.</summary>
public sealed class PromptBuilder
{
    private readonly string contentRootPath;
    private readonly Dictionary<string, (string Source, Func<string> Read)> registrations = new(StringComparer.OrdinalIgnoreCase);

    internal PromptBuilder(string contentRootPath)
    {
        this.contentRootPath = contentRootPath;
    }

    /// <summary>Adds a Markdown file to load as prompt text.</summary>
    /// <param name="path">An absolute path or a path relative to the configured content root.</param>
    /// <param name="key">The lookup key. Uses the filename without its extension when null.</param>
    /// <returns>This builder, for chaining registrations.</returns>
    /// <exception cref="ArgumentException">The path or effective key is empty or whitespace, or the path is invalid.</exception>
    /// <exception cref="InvalidOperationException">The effective key is already registered, ignoring case.</exception>
    public PromptBuilder WithPrompt(string path, string? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path, contentRootPath);
        key ??= Path.GetFileNameWithoutExtension(fullPath);
        return Register(key, fullPath, () => File.ReadAllText(fullPath));
    }

    /// <summary>Adds a Markdown resource embedded in an assembly to load as prompt text.</summary>
    /// <param name="assembly">The assembly containing the resource.</param>
    /// <param name="resourceName">The exact, case-sensitive manifest resource name, such as the project's <c>LogicalName</c>.</param>
    /// <param name="key">The lookup key. Uses the filename portion of the resource name without its extension when null.</param>
    /// <returns>This builder, for chaining registrations.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assembly"/> is null.</exception>
    /// <exception cref="ArgumentException">The resource name or effective key is empty or whitespace.</exception>
    /// <exception cref="InvalidOperationException">The effective key is already registered, ignoring case.</exception>
    public PromptBuilder WithEmbeddedPrompt(Assembly assembly, string resourceName, string? key = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);
        key ??= Path.GetFileNameWithoutExtension(resourceName.Replace('\\', '/'));

        return Register(key, resourceName, () =>
        {
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException(
                    $"Embedded prompt resource '{resourceName}' was not found in assembly '{assembly.FullName}'.", resourceName);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });
    }

    private PromptBuilder Register(string key, string source, Func<string> read)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (!registrations.TryAdd(key, (source, read)))
        {
            throw new InvalidOperationException($"Prompt key '{key}' is already registered for '{registrations[key].Source}'.");
        }

        return this;
    }

    internal IPromptProvider Load()
    {
        var prompts = new Dictionary<string, string>(registrations.Count, registrations.Comparer);
        foreach (var (key, registration) in registrations)
        {
            prompts.Add(key, registration.Read());
        }

        return new PromptProvider(prompts);
    }
}
