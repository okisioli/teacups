namespace Okisioli.Teacups.Connect.Spotify;

/// <summary>An in-memory Spotify PKCE request that can be exchanged once.</summary>
public sealed class SpotifyPkceAuthorization
{
    private readonly string state;
    private string? verifier;

    internal SpotifyPkceAuthorization(Uri authorizationUrl, string clientId, string redirectUri, string state, string verifier)
    {
        AuthorizationUrl = authorizationUrl;
        ClientId = clientId;
        RedirectUri = redirectUri;
        this.state = state;
        this.verifier = verifier;
    }

    /// <summary>The URL to open in the user's browser.</summary>
    public Uri AuthorizationUrl { get; }

    internal string ClientId { get; }

    internal string RedirectUri { get; }

    internal string ConsumeVerifier(string callbackState)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(callbackState);
        if (!string.Equals(state, callbackState, StringComparison.Ordinal))
            throw new ArgumentException("The Spotify callback state does not match this authorization request.", nameof(callbackState));

        return Interlocked.Exchange(ref verifier, null)
            ?? throw new InvalidOperationException("This Spotify authorization request has already been consumed.");
    }
}
