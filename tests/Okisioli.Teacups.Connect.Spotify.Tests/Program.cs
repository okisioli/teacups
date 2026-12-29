using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using Okisioli.Teacups.Connect.Spotify;

const string clientId = "test-client";
const string code = "test+code";
const string tokenJson = """{"access_token":"fake-access","refresh_token":"fake-refresh","expires_in":3600,"token_type":"Bearer"}""";
var redirect = new Uri("http://127.0.0.1:8888/callback");
var tests = new Func<Task>[]
{
    ExchangePkceCodeAsync_ValidCallback_RequestsAndReturnsTokens,
    ExchangePkceCodeAsync_InvalidStateOrCode_SendsNoRequest,
    ExchangePkceCodeAsync_CanceledExchange_ConsumesRequest,
    ExchangePkceCodeAsync_RejectedExchange_ConsumesRequest,
    ExchangePkceCodeAsync_MissingRefreshToken_RejectsResponse,
    BeginPkceAuthorization_VariousInputs_ValidatesConfiguration,
    ExchangeCodeAsync_ConfidentialClient_SendsBasicCredentials
};

foreach (var test in tests)
{
    await test();
    Console.WriteLine($"PASS {test.Method.Name}");
}

async Task ExchangePkceCodeAsync_ValidCallback_RequestsAndReturnsTokens()
{
    var pending = Begin();
    var query = HttpUtility.ParseQueryString(pending.AuthorizationUrl.Query);
    var secondQuery = HttpUtility.ParseQueryString(Begin().AuthorizationUrl.Query);
    Check(pending.AuthorizationUrl.GetLeftPart(UriPartial.Path) == SpotifyOAuthClient.AuthorizationEndpoint &&
        query["response_type"] == "code" && query["client_id"] == clientId &&
        query["redirect_uri"] == redirect.OriginalString &&
        query["scope"] == "user-read-currently-playing user-read-playback-state", "Authorization URL fields");
    Check(query["state"] != secondQuery["state"] && query["code_challenge"] != secondQuery["code_challenge"],
        "Fresh state and challenge");
    Check(query["code_challenge_method"] == "S256" && query["code_verifier"] is null, "Public PKCE URL fields");

    using var handler = new StubHandler(async (message, cancellationToken) =>
    {
        Check(message.Method == HttpMethod.Post && message.RequestUri?.AbsoluteUri == SpotifyOAuthClient.TokenEndpoint,
            "Token endpoint and method");
        Check(message.Headers.Authorization is null, "No authorization header");
        Check(message.Content!.Headers.ContentType?.MediaType == "application/x-www-form-urlencoded", "Token form type");
        var fields = HttpUtility.ParseQueryString(await message.Content.ReadAsStringAsync(cancellationToken));
        Check(fields.Count == 5 && fields["grant_type"] == "authorization_code" && fields["client_id"] == clientId &&
            fields["code"] == code && fields["redirect_uri"] == redirect.OriginalString, "Token form fields");
        var verifier = fields["code_verifier"];
        Check(verifier?.Length == 43 &&
            Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))) == query["code_challenge"],
            "Verifier matches S256 challenge");
        return Reply(tokenJson);
    });
    using var http = new HttpClient(handler);
    var spotify = new SpotifyOAuthClient(http);
    var tokens = await spotify.ExchangePkceCodeAsync(pending, code, State(pending));
    Check(tokens.AccessToken == "fake-access" && tokens.RefreshToken == "fake-refresh" &&
        tokens.ExpiresIn == 3600 && tokens.TokenType == "Bearer", "Parsed token result");
    await Throws<InvalidOperationException>(() => spotify.ExchangePkceCodeAsync(pending, code, State(pending)));
    Check(handler.RequestCount == 1, "Successful exchange is single-use");
}

async Task ExchangePkceCodeAsync_InvalidStateOrCode_SendsNoRequest()
{
    var pending = Begin();
    using var handler = new StubHandler((_, _) => Task.FromResult(Reply(tokenJson)));
    using var http = new HttpClient(handler);
    var spotify = new SpotifyOAuthClient(http);
    await Throws<ArgumentException>(() => spotify.ExchangePkceCodeAsync(pending, code, State(Begin())));
    await Throws<ArgumentException>(() => spotify.ExchangePkceCodeAsync(pending, code, ""));
    await Throws<ArgumentException>(() => spotify.ExchangePkceCodeAsync(pending, "", State(pending)));
    Check(handler.RequestCount == 0, "Invalid callbacks do not reach Spotify");
    await spotify.ExchangePkceCodeAsync(pending, code, State(pending));
    Check(handler.RequestCount == 1, "Invalid callbacks leave the legitimate request usable");
}

async Task ExchangePkceCodeAsync_CanceledExchange_ConsumesRequest()
{
    var pending = Begin();
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    using var handler = new StubHandler(async (_, cancellationToken) =>
    {
        started.SetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return Reply(tokenJson);
    });
    using var http = new HttpClient(handler);
    using var cancellation = new CancellationTokenSource();
    var spotify = new SpotifyOAuthClient(http);
    var exchange = spotify.ExchangePkceCodeAsync(pending, code, State(pending), cancellation.Token);
    await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    try
    {
        await Throws<InvalidOperationException>(() => spotify.ExchangePkceCodeAsync(pending, code, State(pending)));
    }
    finally
    {
        cancellation.Cancel();
    }
    await Throws<OperationCanceledException>(() => exchange);
    Check(handler.RequestCount == 1, "Concurrent exchange sends one request");
}

async Task ExchangePkceCodeAsync_RejectedExchange_ConsumesRequest()
{
    var pending = Begin();
    using var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)));
    using var http = new HttpClient(handler);
    var spotify = new SpotifyOAuthClient(http);
    await Throws<HttpRequestException>(() => spotify.ExchangePkceCodeAsync(pending, code, State(pending)));
    await Throws<InvalidOperationException>(() => spotify.ExchangePkceCodeAsync(pending, code, State(pending)));
    Check(handler.RequestCount == 1, "Failed exchange is single-use");
}

async Task ExchangePkceCodeAsync_MissingRefreshToken_RejectsResponse()
{
    var pending = Begin();
    using var handler = new StubHandler((_, _) => Task.FromResult(Reply("""{"access_token":"fake-access","expires_in":3600}""")));
    using var http = new HttpClient(handler);
    var spotify = new SpotifyOAuthClient(http);
    await Throws<JsonException>(() => spotify.ExchangePkceCodeAsync(pending, code, State(pending)));
}

async Task BeginPkceAuthorization_VariousInputs_ValidatesConfiguration()
{
    await Throws<ArgumentException>(() => Task.FromResult(SpotifyOAuthClient.BeginPkceAuthorization("", redirect, [])));
    await Throws<ArgumentException>(() => Task.FromResult(SpotifyOAuthClient.BeginPkceAuthorization(clientId, redirect, ["two scopes"])));
    foreach (var invalid in new[] { "relative", "http://localhost:8888/callback", "http://example.test/callback", "https://example.test/callback#fragment" })
    {
        await Throws<ArgumentException>(() => Task.FromResult(
            SpotifyOAuthClient.BeginPkceAuthorization(clientId, new Uri(invalid, UriKind.RelativeOrAbsolute), [])));
    }
    foreach (var valid in new[] { "http://[::1]:8888/callback", "https://example.test/spotify", "com.example.myapp://spotify/callback" })
    {
        var pending = SpotifyOAuthClient.BeginPkceAuthorization(clientId, new Uri(valid), []);
        Check(HttpUtility.ParseQueryString(pending.AuthorizationUrl.Query)["redirect_uri"] == valid, "Redirect URI preserved");
    }
}

async Task ExchangeCodeAsync_ConfidentialClient_SendsBasicCredentials()
{
    using var handler = new StubHandler(async (message, cancellationToken) =>
    {
        Check(message.Headers.Authorization?.Scheme == "Basic" &&
            message.Headers.Authorization.Parameter == Convert.ToBase64String(Encoding.UTF8.GetBytes("test-client:test-secret")),
            "Server flow still uses Basic authentication");
        var fields = HttpUtility.ParseQueryString(await message.Content!.ReadAsStringAsync(cancellationToken));
        Check(fields.Count == 3 && fields["grant_type"] == "authorization_code" &&
            fields["code"] == code && fields["redirect_uri"] == redirect.AbsoluteUri, "Server exchange fields");
        return Reply(tokenJson);
    });
    using var http = new HttpClient(handler);
    var spotify = new SpotifyOAuthClient(http);
    var tokens = await spotify.ExchangeCodeAsync(clientId, "test-secret", code, redirect);
    Check(tokens.RefreshToken == "fake-refresh", "Server exchange returns refresh token");
}

SpotifyPkceAuthorization Begin() => SpotifyOAuthClient.BeginPkceAuthorization(
    clientId, redirect, ["user-read-currently-playing", "user-read-playback-state"]);

static string State(SpotifyPkceAuthorization pending) =>
    HttpUtility.ParseQueryString(pending.AuthorizationUrl.Query)["state"]!;

static HttpResponseMessage Reply(string json) => new(HttpStatusCode.OK)
{
    Content = new StringContent(json, Encoding.UTF8, "application/json")
};

static void Check(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException(description);
}

static async Task Throws<T>(Func<Task> run) where T : Exception
{
    try
    {
        await run();
    }
    catch (T)
    {
        return;
    }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}

sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    public int RequestCount { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestCount++;
        return send(request, cancellationToken);
    }
}
