using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;

namespace Web.Bff.Tests.Support;

/// <summary>
/// Identity's token and revocation endpoints as Web.Bff's back channel sees them, shared by every Web.Bff host of a test
/// (one primary handler for all of them). Behaves like the real one where it matters: each refresh token works once
/// (a second use is reuse: the whole session is revoked), revoking any token of a session ends the session. Counts the
/// calls; never logs a body. <see cref="HoldRefreshes"/> keeps refresh answers back until <see cref="ReleaseRefreshes"/>.
/// </summary>
internal sealed class FakeIdentity : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, string> _sessionOfToken = new();
    private readonly ConcurrentDictionary<string, bool> _consumed = new();
    private readonly ConcurrentDictionary<string, bool> _endedSessions = new();
    private readonly ConcurrentQueue<string> _revoked = new();
    private readonly ConcurrentQueue<string> _issued = new();
    private TaskCompletionSource _gate = Completed();
    private int _counter;
    private int _refreshCalls;

    public const string AccessTokenLifetimeSeconds = "900";

    /// <summary>Calls to the token endpoint with <c>grant_type=refresh_token</c>.</summary>
    public int RefreshCalls => Volatile.Read(ref _refreshCalls);

    /// <summary>Refresh tokens handed out (code exchange and refresh), in order.</summary>
    public IReadOnlyList<string> Issued => [.. _issued];

    /// <summary>Refresh tokens sent to the revocation endpoint, in order.</summary>
    public IReadOnlyList<string> Revoked => [.. _revoked];

    /// <summary>Makes the token endpoint answer <c>503</c>-like failures (connection refused) while true.</summary>
    public bool Down { get; set; }

    /// <summary>Signalled when a refresh call arrived (before it is held).</summary>
    public TaskCompletionSource RefreshArrived { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void HoldRefreshes()
    {
        _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RefreshArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void ReleaseRefreshes() => _gate.TrySetResult();

    public bool IsSessionEnded(string refreshToken) =>
        _sessionOfToken.TryGetValue(refreshToken, out var session) && _endedSessions.ContainsKey(session);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Down)
        {
            throw new HttpRequestException("Connection refused (fake Identity down)");
        }

        var form = (await request.Content!.ReadAsStringAsync(cancellationToken))
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => WebUtility.UrlDecode(pair[0]), pair => WebUtility.UrlDecode(pair[1]));

        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/connect/revoke", StringComparison.Ordinal))
        {
            var token = form["token"];
            _revoked.Enqueue(token);
            if (_sessionOfToken.TryGetValue(token, out var session))
            {
                _endedSessions[session] = true;
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        return form["grant_type"] switch
        {
            "authorization_code" => Issue(Guid.NewGuid().ToString("N")),
            "refresh_token" => await RefreshAsync(form["refresh_token"]),
            _ => Error("unsupported_grant_type"),
        };
    }

    // Shared by every host: the HTTP client factory disposes its handlers; this one lives as long as the test.
    protected override void Dispose(bool disposing)
    {
    }

    private async Task<HttpResponseMessage> RefreshAsync(string refreshToken)
    {
        Interlocked.Increment(ref _refreshCalls);
        RefreshArrived.TrySetResult();
        await _gate.Task;

        if (!_sessionOfToken.TryGetValue(refreshToken, out var session) || _endedSessions.ContainsKey(session))
        {
            return Error("invalid_grant");
        }

        if (!_consumed.TryAdd(refreshToken, true))
        {
            // Reuse of a rotated token: treated as theft, the whole session ends.
            _endedSessions[session] = true;
            return Error("invalid_grant");
        }

        return Issue(session);
    }

    private HttpResponseMessage Issue(string session)
    {
        var n = Interlocked.Increment(ref _counter);
        var refreshToken = $"rt-{n}-{Guid.NewGuid():N}";
        _sessionOfToken[refreshToken] = session;
        _issued.Enqueue(refreshToken);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new Dictionary<string, object>
            {
                ["access_token"] = $"at-{n}",
                ["token_type"] = "Bearer",
                ["expires_in"] = int.Parse(AccessTokenLifetimeSeconds, System.Globalization.CultureInfo.InvariantCulture),
                ["refresh_token"] = refreshToken,
            }),
        };
    }

    private static HttpResponseMessage Error(string error) =>
        new(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new Dictionary<string, string> { ["error"] = error }) };

    private static TaskCompletionSource Completed()
    {
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        source.SetResult();
        return source;
    }
}
