using System.Text.Json.Serialization;

namespace Okisioli.Teacups.Connect.Spotify;

/// <summary>The credentials and access-token lifetime returned by Spotify's token endpoint.</summary>
public sealed class SpotifyOAuthTokens
{
    private readonly string? refreshToken;

    /// <summary>The access token for Spotify API requests.</summary>
    [JsonPropertyName("access_token")]
    public required string AccessToken { get; init; }

    /// <summary>The refresh token, when issued or replaced by Spotify.</summary>
    [JsonPropertyName("refresh_token")]
    public string? RefreshToken
    {
        get => refreshToken;
        init => refreshToken = string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>The access-token lifetime in seconds.</summary>
    [JsonPropertyName("expires_in")]
    public required int ExpiresIn { get; init; }

    /// <summary>The token type returned by Spotify, typically Bearer.</summary>
    [JsonPropertyName("token_type")]
    public string? TokenType { get; init; }
}
