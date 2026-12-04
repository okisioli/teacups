namespace Okisioli.Teacups.Prompts;

/// <summary>Registers individual Markdown prompt files for startup loading.</summary>
public sealed class PromptBuilder
{
    private readonly string contentRootPath;
    private readonly Dictionary<string, string> paths = new(StringComparer.OrdinalIgnoreCase);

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
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (!paths.TryAdd(key, fullPath))
        {
            throw new InvalidOperationException($"Prompt key '{key}' is already registered for '{paths[key]}'.");
        }

        return this;
    }

    internal IPromptProvider Load()
    {
        var prompts = new Dictionary<string, string>(paths.Count, paths.Comparer);
        foreach (var (key, path) in paths)
        {
            prompts.Add(key, File.ReadAllText(path));
        }

        return new FilePromptProvider(prompts);
    }
}
