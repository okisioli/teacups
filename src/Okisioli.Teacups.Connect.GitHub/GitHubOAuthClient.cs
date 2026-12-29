using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace Okisioli.Teacups.Connect.GitHub;

/// <summary>Starts GitHub OAuth authorization-code requests and exchanges or refreshes tokens on a trusted server.</summary>
public sealed class GitHubOAuthClient(HttpClient httpClient)
{
    private const string AuthorizeUrl = "https://github.com/login/oauth/authorize";
    private const string TokenUrl = "https://github.com/login/oauth/access_token";

    /// <summary>Creates a browser authorization request with fresh state and a PKCE challenge.</summary>
    /// <remarks>Retain the state and verifier on the server and validate the returned state before exchanging the code.</remarks>
    public GitHubAuthorization BeginAuthorization(
        string clientId, Uri callback, string scope, string? prompt = null)
    {
        var state = RandomToken(32);
        var verifier = RandomToken(48);
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var fields = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = callback.AbsoluteUri,
            ["scope"] = scope,
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256"
        };
        if (prompt is not null)
            fields.Add("prompt", prompt);

        var query = string.Join("&", fields.Select(field =>
            $"{field.Key}={Uri.EscapeDataString(field.Value)}"));
        return new GitHubAuthorization(new Uri($"{AuthorizeUrl}?{query}"), state, verifier);
    }

    /// <summary>Exchanges a verified authorization callback for a user access token.</summary>
    public Task<GitHubOAuthTokens> ExchangeCodeAsync(
        string clientId, string clientSecret, string code, Uri callback, string verifier,
        CancellationToken cancellationToken = default) =>
        RequestTokenAsync(clientId, clientSecret, new Dictionary<string, string>
        {
            ["code"] = code,
            ["redirect_uri"] = callback.AbsoluteUri,
            ["code_verifier"] = verifier
        }, cancellationToken);

    /// <summary>Exchanges a refresh token for a new user access token.</summary>
    public Task<GitHubOAuthTokens> RefreshAsync(
        string clientId, string clientSecret, string refreshToken, CancellationToken cancellationToken = default) =>
        RequestTokenAsync(clientId, clientSecret, new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken
        }, cancellationToken);

    private async Task<GitHubOAuthTokens> RequestTokenAsync(
        string clientId, string clientSecret, Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        fields.Add("client_id", clientId);
        fields.Add("client_secret", clientSecret);
        using var request = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
        request.Headers.Accept.ParseAdd("application/json");
        request.Content = new FormUrlEncodedContent(fields);

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<GitHubOAuthTokens>(cancellationToken).ConfigureAwait(false);
        return tokens?.AccessToken is { Length: > 0 }
            ? tokens
            : throw new HttpRequestException("GitHub did not return an access token.");
    }

    private static string RandomToken(int byteCount) => Base64Url(RandomNumberGenerator.GetBytes(byteCount));

    private static string Base64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
