using Identity.Application.Abstractions;
using Identity.Domain.Users;
using OpenIddict.Abstractions;

namespace Identity.Infrastructure.Sessions;

/// <summary>
/// <see cref="ISessionStore"/> over OpenIddict: a session is an OpenIddict authorization (one per sign-in through the
/// authorization endpoint; its id is the <c>sid</c> claim). Revoking it also revokes its tokens, so the refresh token
/// stops working at once. Note: OpenIddict's stores save on their own (outside the use case's unit of work).
/// </summary>
internal sealed class OpenIddictSessionStore(
    IOpenIddictAuthorizationManager authorizations, IOpenIddictApplicationManager applications, IOpenIddictTokenManager tokens) : ISessionStore
{
    private const int MaxListed = 50;

    public async Task<IReadOnlyList<SessionDto>> ListAsync(UserId userId, CancellationToken cancellationToken)
    {
        var clientIds = new Dictionary<string, string?>();
        var sessions = new List<SessionDto>();
        await foreach (var authorization in authorizations.FindBySubjectAsync(userId.ToString(), cancellationToken))
        {
            var applicationId = await authorizations.GetApplicationIdAsync(authorization, cancellationToken);
            string? clientId = null;
            if (applicationId is not null && !clientIds.TryGetValue(applicationId, out clientId))
            {
                var application = await applications.FindByIdAsync(applicationId, cancellationToken);
                clientId = application is null ? null : await applications.GetClientIdAsync(application, cancellationToken);
                clientIds[applicationId] = clientId;
            }

            sessions.Add(new SessionDto(
                await authorizations.GetIdAsync(authorization, cancellationToken) ?? string.Empty,
                clientId,
                (await authorizations.GetCreationDateAsync(authorization, cancellationToken))?.UtcDateTime,
                await authorizations.GetStatusAsync(authorization, cancellationToken) ?? string.Empty));
        }

        return [.. sessions.OrderByDescending(s => s.CreatedAtUtc).Take(MaxListed)];
    }

    public async Task<bool> RevokeAsync(UserId userId, string sessionId, CancellationToken cancellationToken)
    {
        var authorization = await authorizations.FindByIdAsync(sessionId, cancellationToken);
        if (authorization is null || await authorizations.GetSubjectAsync(authorization, cancellationToken) != userId.ToString())
        {
            return false;
        }

        await RevokeAsync(authorization, sessionId, cancellationToken);
        return true;
    }

    public async Task<int> RevokeAllAsync(UserId userId, CancellationToken cancellationToken)
    {
        var valid = new List<(object Authorization, string Id)>();
        await foreach (var authorization in authorizations.FindBySubjectAsync(userId.ToString(), cancellationToken))
        {
            if (await authorizations.HasStatusAsync(authorization, OpenIddictConstants.Statuses.Valid, cancellationToken))
            {
                valid.Add((authorization, (await authorizations.GetIdAsync(authorization, cancellationToken))!));
            }
        }

        foreach (var (authorization, id) in valid)
        {
            await RevokeAsync(authorization, id, cancellationToken);
        }

        return valid.Count;
    }

    private async Task RevokeAsync(object authorization, string id, CancellationToken cancellationToken)
    {
        await authorizations.TryRevokeAsync(authorization, cancellationToken);
        await tokens.RevokeByAuthorizationIdAsync(id, cancellationToken);
    }
}
