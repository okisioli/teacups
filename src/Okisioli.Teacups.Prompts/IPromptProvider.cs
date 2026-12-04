namespace Okisioli.Teacups.Prompts;

/// <summary>Provides the text of prompts loaded at application startup.</summary>
public interface IPromptProvider
{
    /// <summary>Returns the original prompt text for the specified key.</summary>
    /// <param name="key">The registered prompt key, matched without regard to case.</param>
    /// <exception cref="ArgumentException"><paramref name="key"/> is null, empty, or whitespace.</exception>
    /// <exception cref="KeyNotFoundException">No prompt was registered for <paramref name="key"/>.</exception>
    string Get(string key);
}
