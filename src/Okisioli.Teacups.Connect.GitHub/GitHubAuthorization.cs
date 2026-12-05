namespace Okisioli.Teacups.Connect.GitHub;

/// <summary>The browser URL and the values needed to verify and complete an OAuth request.</summary>
public sealed class GitHubAuthorization
{
    internal GitHubAuthorization(Uri url, string state, string verifier)
    {
        Url = url;
        State = state;
        Verifier = verifier;
    }

    /// <summary>Gets the GitHub authorization URL.</summary>
    public Uri Url { get; }

    /// <summary>Gets the state to compare against the callback.</summary>
    public string State { get; }

    /// <summary>Gets the PKCE verifier to send when exchanging the callback code.</summary>
    public string Verifier { get; }
}
