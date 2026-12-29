namespace Okisioli.Teacups.Connect.GitHub;

/// <summary>Indicates that GitHub CLI could not be found or could not complete an authentication command.</summary>
public sealed class GitHubCliException : Exception
{
    internal GitHubCliException(string message, bool isMissing = false, Exception? inner = null)
        : base(message, inner) => IsMissing = isMissing;

    /// <summary>Gets whether the GitHub CLI executable was missing.</summary>
    public bool IsMissing { get; }
}
