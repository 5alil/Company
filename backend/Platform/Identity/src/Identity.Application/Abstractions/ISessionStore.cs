using Identity.Domain.Users;

namespace Identity.Application.Abstractions;

/// <summary>A signed-in session: one sign-in through the authorization endpoint, with its refresh-token chain.</summary>
/// <param name="Id">Session id; the <c>sid</c> claim of the tokens issued in it.</param>
/// <param name="ClientId">Application the session was opened for, e.g. <c>web-bff</c>.</param>
/// <param name="Status"><c>valid</c> or <c>revoked</c>.</param>
public sealed record SessionDto(string Id, string? ClientId, DateTime? CreatedAtUtc, string Status);

/// <summary>
/// Sessions and their tokens, kept by the OpenID Connect server (Infrastructure). Revoking a session makes its refresh
/// token unusable at once; access tokens already issued live until they expire (15 minutes).
/// </summary>
public interface ISessionStore
{
    Task<IReadOnlyList<SessionDto>> ListAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>Revokes one session of the user. Returns false when the user has no such session.</summary>
    Task<bool> RevokeAsync(UserId userId, string sessionId, CancellationToken cancellationToken);

    /// <summary>Revokes every session of the user. Returns how many were still valid.</summary>
    Task<int> RevokeAllAsync(UserId userId, CancellationToken cancellationToken);
}
