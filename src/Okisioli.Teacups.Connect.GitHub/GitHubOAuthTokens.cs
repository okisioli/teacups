using System.Text.Json.Serialization;

namespace Okisioli.Teacups.Connect.GitHub;

/// <summary>The access and refresh credentials returned by GitHub OAuth.</summary>
public sealed class GitHubOAuthTokens
{
    /// <summary>Gets the user access token.</summary>
    [JsonPropertyName("access_token")]
    public string AccessToken { get; init; } = "";

    /// <summary>Gets the refresh token when GitHub issues one.</summary>
    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; init; }

    /// <summary>Gets the access token lifetime in seconds when GitHub reports an expiry.</summary>
    [JsonPropertyName("expires_in")]
    public int? ExpiresIn { get; init; }

    /// <summary>Gets the refresh token lifetime in seconds when GitHub reports an expiry.</summary>
    [JsonPropertyName("refresh_token_expires_in")]
    public int? RefreshTokenExpiresIn { get; init; }
}
