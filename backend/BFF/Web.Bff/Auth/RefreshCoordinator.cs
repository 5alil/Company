using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Web.Bff.Auth;

/// <summary>
/// Single-flight refresh per session (docs/AUTH-PLAN.md §12, spike finding 3). Identity accepts each refresh token once:
/// a second use is treated as theft and ends the session. So every request presenting the same refresh token, at the
/// same time or within <see cref="BffAuthOptions.RefreshSharingWindow"/> after (two tabs, a retried request), shares
/// one call to Identity and gets the same new tokens.
/// </summary>
/// <remarks>
/// Per Web.Bff instance. Several instances need sticky sessions or a shared store for this (not needed in development).
/// </remarks>
public sealed class RefreshCoordinator(IServiceScopeFactory scopes, IOptions<BffAuthOptions> options, TimeProvider time)
{
    private readonly ConcurrentDictionary<string, Flight> flights = new();

    public Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        RemoveExpired(now);

        // The key is a hash: the dictionary never holds the token itself.
        var flight = flights.GetOrAdd(Key(refreshToken), _ => new Flight(now, new Lazy<Task<TokenResult>>(() => CallIdentityAsync(refreshToken))));

        // The shared call is not cancelled by one caller going away; that caller just stops waiting.
        return flight.Result.Value.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Sign-out: drops every shared result of the session's refresh chain (the result obtained with
    /// <paramref name="refreshToken"/>, the one that handed it out, the one before that, ...), so an older cookie cannot
    /// pick up the revoked session's tokens during the sharing window.
    /// </summary>
    public void Forget(string refreshToken)
    {
        var chain = new HashSet<string> { Key(refreshToken) };
        flights.TryRemove(Key(refreshToken), out _);
        bool removed;
        do
        {
            removed = false;
            foreach (var (key, flight) in flights)
            {
                if (flight.Result.IsValueCreated && flight.Result.Value is { IsCompletedSuccessfully: true } done
                    && done.Result.RefreshToken is { } handedOut && chain.Contains(Key(handedOut)) && flights.TryRemove(key, out _))
                {
                    chain.Add(key);
                    removed = true;
                }
            }
        }
        while (removed);
    }

    private static string Key(string refreshToken) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    private async Task<TokenResult> CallIdentityAsync(string refreshToken)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityTokenClient>().RefreshAsync(refreshToken, CancellationToken.None);
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        var window = options.Value.RefreshSharingWindow;
        foreach (var (key, flight) in flights)
        {
            if (flight.Result.IsValueCreated && flight.Result.Value.IsCompleted && now - flight.StartedAt > window)
            {
                flights.TryRemove(key, out _);
            }
        }
    }

    private sealed record Flight(DateTimeOffset StartedAt, Lazy<Task<TokenResult>> Result);
}
