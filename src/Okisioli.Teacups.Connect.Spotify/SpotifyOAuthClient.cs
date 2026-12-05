using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Okisioli.Teacups.Connect.Spotify;

/// <summary>Connects a Spotify account through the authorization-code flow on a trusted server.</summary>
public sealed class SpotifyOAuthClient(HttpClient httpClient)
{
    /// <summary>The Spotify authorization endpoint.</summary>
    public const string AuthorizationEndpoint = "https://accounts.spotify.com/authorize";

    /// <summary>The Spotify token endpoint.</summary>
    public const string TokenEndpoint = "https://accounts.spotify.com/api/token";

    /// <summary>Creates a Spotify authorization URL using the application's protected or unpredictable state.</summary>
    /// <remarks>Bind state to the initiating browser, validate and consume it on callback before exchanging the
    /// code, and use the exact registered redirect URI for both operations.</remarks>
    public static Uri CreateAuthorizationUrl(string clientId, Uri redirectUri, IEnumerable<string> scopes, string state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(state);

        var fields = new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri.AbsoluteUri,
            ["scope"] = string.Join(" ", scopes),
            ["state"] = state
        };
        var query = string.Join("&", fields.Select(field => $"{field.Key}={Uri.EscapeDataString(field.Value)}"));
        return new Uri($"{AuthorizationEndpoint}?{query}");
    }

    /// <summary>Exchanges a code from a validated callback for access and refresh tokens.</summary>
    /// <exception cref="HttpRequestException">Spotify rejected the request or the request failed to reach Spotify.</exception>
    /// <exception cref="JsonException">Spotify did not return valid token data.</exception>
    public async Task<SpotifyOAuthTokens> ExchangeCodeAsync(
        string clientId, string clientSecret, string code, Uri redirectUri, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        var tokens = await RequestTokenAsync(clientId, clientSecret, new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri.AbsoluteUri
        }, cancellationToken).ConfigureAwait(false);

        return tokens.RefreshToken is not null
            ? tokens
            : throw new JsonException("Spotify did not return a refresh token for the authorization code.");
    }

    /// <summary>Refreshes an access token. Keep the existing refresh token if Spotify omits a replacement.</summary>
    /// <exception cref="HttpRequestException">Spotify rejected the request or the request failed to reach Spotify.</exception>
    /// <exception cref="JsonException">Spotify did not return valid token data.</exception>
    public Task<SpotifyOAuthTokens> RefreshAsync(
        string clientId, string clientSecret, string refreshToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        return RequestTokenAsync(clientId, clientSecret, new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken
        }, cancellationToken);
    }

    private async Task<SpotifyOAuthTokens> RequestTokenAsync(
        string clientId, string clientSecret, Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientSecret);

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}")));
        request.Content = new FormUrlEncodedContent(fields);

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var retryAfter = response.Headers.RetryAfter;
            throw new SpotifyTokenRateLimitException(retryAfter?.Delta ?? retryAfter?.Date - DateTimeOffset.UtcNow);
        }

        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<SpotifyOAuthTokens>(cancellationToken).ConfigureAwait(false);
        return tokens is not null && !string.IsNullOrWhiteSpace(tokens.AccessToken) && tokens.ExpiresIn > 0
            ? tokens
            : throw new JsonException("Spotify did not return a valid access token and lifetime.");
    }
}
