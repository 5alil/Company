using AuthZ.Application.Features.UserAccess;
using AuthZ.Application.Features.UserAccess.Queries;
using AuthZ.Domain.Roles;
using BB.Domain;

namespace AuthZ.Application.Features.Roles.Queries.ListRoleUsers;

/// <summary>Handles <see cref="ListRoleUsersQuery"/>: users ordered by user name.</summary>
public sealed class ListRoleUsersQueryHandler(IRoleRepository roles, IUserAccessReadStore users)
{
    public async Task<Result<IReadOnlyList<UserSummaryDto>>> Handle(ListRoleUsersQuery query, CancellationToken cancellationToken)
    {
        var id = new RoleId(query.RoleId);
        if (await roles.GetByIdAsync(id, cancellationToken) is null)
        {
            return RoleErrors.NotFound(id);
        }

        return Result.Success(await users.ListByRoleAsync(id.Value, cancellationToken));
    }
}
