using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Okisioli.Teacups.Connect.Spotify;

/// <summary>Connects a Spotify account through Spotify's confidential or PKCE authorization-code flow.</summary>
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

        return BuildAuthorizationUrl(new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri.AbsoluteUri,
            ["scope"] = string.Join(" ", scopes),
            ["state"] = state
        });
    }

    /// <summary>Creates a single-use PKCE request for a public client.</summary>
    /// <remarks>Open the request's authorization URL in the browser and retain the request in memory
    /// until the platform callback arrives. Discard it if the user denies consent or cancels sign-in.</remarks>
    public static SpotifyPkceAuthorization BeginPkceAuthorization(
        string clientId, Uri redirectUri, IEnumerable<string> scopes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        ArgumentNullException.ThrowIfNull(redirectUri);
        ArgumentNullException.ThrowIfNull(scopes);
        if (!redirectUri.IsAbsoluteUri || redirectUri.IsFile || redirectUri.Fragment.Length != 0 ||
            redirectUri.UserInfo.Length != 0 || redirectUri.IdnHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            (redirectUri.Scheme == Uri.UriSchemeHttp &&
                (!IPAddress.TryParse(redirectUri.IdnHost, out var address) || !IPAddress.IsLoopback(address))))
        {
            throw new ArgumentException("Use an HTTPS URI, an HTTP loopback IP URI, or an app callback URI.", nameof(redirectUri));
        }

        var scope = string.Join(" ", scopes.Select(value =>
        {
            if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsWhiteSpace))
                throw new ArgumentException("Provide one Spotify scope per entry.", nameof(scopes));
            return value;
        }));

        var verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var state = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var authorizationUrl = BuildAuthorizationUrl(new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri.OriginalString,
            ["scope"] = scope,
            ["state"] = state,
            ["code_challenge_method"] = "S256",
            ["code_challenge"] = challenge
        });

        return new SpotifyPkceAuthorization(authorizationUrl, clientId, redirectUri.OriginalString, state, verifier);
    }

    /// <summary>Validates state and exchanges a successful platform callback's authorization code for tokens.</summary>
    /// <remarks>Use an HTTP client without default authorization credentials. Once the exchange begins,
    /// the request is consumed even if Spotify rejects it or the exchange is canceled.</remarks>
    /// <exception cref="ArgumentException">The code or callback state is missing, or state does not match.</exception>
    /// <exception cref="InvalidOperationException">The request was already consumed or the HTTP client has default authorization credentials.</exception>
    /// <exception cref="HttpRequestException">Spotify rejected the request or the request failed to reach Spotify.</exception>
    /// <exception cref="JsonException">Spotify did not return valid token data.</exception>
    public async Task<SpotifyOAuthTokens> ExchangePkceCodeAsync(
        SpotifyPkceAuthorization authorization, string code, string callbackState, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (httpClient.DefaultRequestHeaders.Contains("Authorization"))
            throw new InvalidOperationException("Use an HTTP client without default authorization credentials for PKCE.");

        cancellationToken.ThrowIfCancellationRequested();
        var verifier = authorization.ConsumeVerifier(callbackState);
        var tokens = await RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = authorization.ClientId,
            ["code"] = code,
            ["redirect_uri"] = authorization.RedirectUri,
            ["code_verifier"] = verifier
        }, authorization: null, cancellationToken).ConfigureAwait(false);

        return RequireRefreshToken(tokens);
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

        return RequireRefreshToken(tokens);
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

    private static Uri BuildAuthorizationUrl(Dictionary<string, string> fields)
    {
        var query = string.Join("&", fields.Select(field => $"{field.Key}={Uri.EscapeDataString(field.Value)}"));
        return new Uri($"{AuthorizationEndpoint}?{query}");
    }

    private static SpotifyOAuthTokens RequireRefreshToken(SpotifyOAuthTokens tokens)
    {
        return tokens.RefreshToken is not null
            ? tokens
            : throw new JsonException("Spotify did not return a refresh token for the authorization code.");
    }

    private async Task<SpotifyOAuthTokens> RequestTokenAsync(
        string clientId, string clientSecret, Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientSecret);

        var authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}")));
        return await RequestTokenAsync(fields, authorization, cancellationToken).ConfigureAwait(false);
    }

    private async Task<SpotifyOAuthTokens> RequestTokenAsync(
        Dictionary<string, string> fields, AuthenticationHeaderValue? authorization, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint);
        request.Headers.Authorization = authorization;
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
