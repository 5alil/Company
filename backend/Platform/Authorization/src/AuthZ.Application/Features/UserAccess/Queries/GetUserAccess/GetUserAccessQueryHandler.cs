using AuthZ.Domain.Roles;
using AuthZ.Domain.UserAccess;
using BB.Domain;

namespace AuthZ.Application.Features.UserAccess.Queries.GetUserAccess;

/// <summary>Handles <see cref="GetUserAccessQuery"/>.</summary>
public sealed class GetUserAccessQueryHandler(IUserAccessRepository users, IRoleRepository roles)
{
    public async Task<Result<UserAccessDto>> Handle(GetUserAccessQuery query, CancellationToken cancellationToken)
    {
        var id = new UserId(query.UserId);
        var user = await users.GetByIdAsync(id, cancellationToken);
        return user is null ? UserAccessErrors.NotFound(id) : await UserAccessView.BuildAsync(user, roles, cancellationToken);
    }
}
