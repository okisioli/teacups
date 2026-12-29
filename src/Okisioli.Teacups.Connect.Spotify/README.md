# Spotify connections

Install `Okisioli.Teacups.Connect.Spotify`. In your [Spotify Developer Dashboard](https://developer.spotify.com/dashboard) app settings, copy the **Client ID** and add your exact callback under **Redirect URIs**. For this desktop example, register `http://127.0.0.1:8888/callback`. For mobile, register the HTTPS app link or custom scheme your app handles.

Use PKCE for desktop and mobile. Your app provides the browser and callback handler. Configure only the scopes your app needs. The exchange runs directly against Spotify without a client secret or backend.

```csharp
var redirectUri = new Uri("http://127.0.0.1:8888/callback");
var request = SpotifyOAuthClient.BeginPkceAuthorization(
    clientId, redirectUri, ["user-read-currently-playing"]);
var (code, state) = await OpenBrowserAndReceiveCallbackAsync(request.AuthorizationUrl, redirectUri);
var tokens = await new SpotifyOAuthClient(httpClient).ExchangePkceCodeAsync(request, code, state);
```

For server apps with a client secret, use `CreateAuthorizationUrl` and `ExchangeCodeAsync`.

[Spotify redirect URI requirements](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri)
