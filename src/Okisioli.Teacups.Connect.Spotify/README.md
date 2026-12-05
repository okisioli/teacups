# Spotify connections

`SpotifyOAuthClient` supports Spotify's confidential authorization-code flow on a trusted server. Generate and bind fresh state to the initiating browser, then redirect to Spotify with the scopes your app needs.

```csharp
var authorizationUrl = SpotifyOAuthClient.CreateAuthorizationUrl(
    clientId, redirectUri, ["user-read-currently-playing"], state);
```

On callback, validate and consume state before calling `ExchangeCodeAsync` with the code and the same registered redirect URI. Keep the client secret and tokens on the server. With app accounts, associate the connection with the account that started it. For an app without accounts, use its own browser session to identify the connection.

Call `RefreshAsync` when the access token expires. Save a replacement refresh token when Spotify provides one and keep the original otherwise.

[Spotify authorization-code flow](https://developer.spotify.com/documentation/web-api/tutorials/code-flow) · [Refreshing tokens](https://developer.spotify.com/documentation/web-api/tutorials/refreshing-tokens)
