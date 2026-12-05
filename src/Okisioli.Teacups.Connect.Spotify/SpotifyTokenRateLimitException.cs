using System.Net;

namespace Okisioli.Teacups.Connect.Spotify;

/// <summary>Indicates that Spotify rate-limited a token request.</summary>
public sealed class SpotifyTokenRateLimitException : HttpRequestException
{
    internal SpotifyTokenRateLimitException(TimeSpan? retryAfter)
        : base("Spotify rate-limited the token request.", inner: null, HttpStatusCode.TooManyRequests)
    {
        RetryAfter = retryAfter;
    }

    /// <summary>The server's suggested delay before retrying, if supplied.</summary>
    public TimeSpan? RetryAfter { get; }
}
