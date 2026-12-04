namespace Okisioli.Teacups.Prompts;

internal sealed class FilePromptProvider(IReadOnlyDictionary<string, string> prompts) : IPromptProvider
{
    public string Get(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return prompts.TryGetValue(key, out var prompt)
            ? prompt
            : throw new KeyNotFoundException($"No prompt was registered for key '{key}'.");
    }
}
