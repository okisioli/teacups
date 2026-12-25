# Spotify connections

## Desktop and mobile with PKCE

Open the app in the [Spotify Developer Dashboard](https://developer.spotify.com/dashboard). In **Settings**, copy the **Client ID**, add your callback under **Redirect URIs**, and save. For the desktop example below, register `http://127.0.0.1:8888/callback` exactly. Configure your app with the Client ID, the callback URI it will handle, and only the scopes required by its Spotify API calls. PKCE lets the app exchange the code directly with Spotify using its per-request verifier, so it needs no client secret, server, or edge function.

Start the platform callback handler before opening the browser. Have it deliver the `code` and `state` query parameters from a successful callback and end the attempt if consent is denied or sign-in is canceled.

```csharp
var redirectUri = new Uri("http://127.0.0.1:8888/callback");
var request = SpotifyOAuthClient.BeginPkceAuthorization(
    clientId, redirectUri, ["user-read-currently-playing"]);

// Provided by your app. Listen for the callback and open the system browser.
var (code, state) = await OpenBrowserAndReceiveCallbackAsync(
    request.AuthorizationUrl, redirectUri, cancellationToken);

var spotify = new SpotifyOAuthClient(httpClient);
var tokens = await spotify.ExchangePkceCodeAsync(request, code, state, cancellationToken);
```

Use an HTTP client without default authorization credentials. Keep the request in memory for the sign-in attempt. The exchange validates state and consumes the request once. Start a fresh attempt after an exchange fails. The result includes the access token, its lifetime in seconds (`ExpiresIn`), and the refresh token. Keep tokens out of logs.

- **Desktop**. Bind the listener to the loopback IP and handle the registered path. Spotify permits HTTP for loopback IP literals such as `127.0.0.1` or `[::1]`. Spotify rejects `localhost`. If you choose a dynamic port, register a loopback URI with a port and use the listener's actual port in the PKCE request, keeping the scheme, address, and path the same.
- **Mobile**. Prefer an HTTPS Android App Link or iOS Universal Link, such as `https://auth.example.com/spotify/callback` on a domain you control, and configure the platform's domain association. For a custom scheme, choose one unique to your app, such as `com.example.myapp://spotify/callback`, and register the handler with the OS. Add the exact URI you use to the Spotify Dashboard.

[Spotify PKCE flow](https://developer.spotify.com/documentation/web-api/tutorials/code-pkce-flow) · [Redirect URI requirements](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri) · [Mobile redirect recommendations](https://developer.spotify.com/blog/2025-02-12-increasing-the-security-requirements-for-integrating-with-spotify)

## Confidential server flow

`SpotifyOAuthClient` supports Spotify's confidential authorization-code flow on a trusted server. Generate and bind fresh state to the initiating browser, then redirect to Spotify with the scopes your app needs.

```csharp
var authorizationUrl = SpotifyOAuthClient.CreateAuthorizationUrl(
    clientId, redirectUri, ["user-read-currently-playing"], state);
```

On callback, validate and consume state before calling `ExchangeCodeAsync` with the code and the same registered redirect URI. Keep the client secret and tokens on the server. With app accounts, associate the connection with the account that started it. For an app without accounts, use its own browser session to identify the connection.

Call `RefreshAsync` when the access token expires. Save a replacement refresh token when Spotify provides one and keep the original otherwise.

[Spotify authorization-code flow](https://developer.spotify.com/documentation/web-api/tutorials/code-flow) · [Refreshing tokens](https://developer.spotify.com/documentation/web-api/tutorials/refreshing-tokens)
