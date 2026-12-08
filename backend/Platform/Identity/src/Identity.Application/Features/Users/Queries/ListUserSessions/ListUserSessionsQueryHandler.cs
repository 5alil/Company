using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Queries.ListUserSessions;

/// <summary>Handles <see cref="ListUserSessionsQuery"/>.</summary>
public sealed class ListUserSessionsQueryHandler(IUserRepository users, ISessionStore sessions)
{
    public async Task<Result<IReadOnlyList<SessionDto>>> Handle(ListUserSessionsQuery query, CancellationToken cancellationToken)
    {
        var id = new UserId(query.UserId);
        if (await users.GetByIdAsync(id, cancellationToken) is null)
        {
            return UserErrors.NotFound(id);
        }

        var list = await sessions.ListAsync(id, cancellationToken);
        return Result.Success(list);
    }
}
