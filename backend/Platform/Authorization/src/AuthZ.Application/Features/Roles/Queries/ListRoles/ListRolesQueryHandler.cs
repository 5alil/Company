using AuthZ.Application.Features.UserAccess.Queries;
using AuthZ.Domain.Roles;

namespace AuthZ.Application.Features.Roles.Queries.ListRoles;

/// <summary>Handles <see cref="ListRolesQuery"/>.</summary>
public sealed class ListRolesQueryHandler(IRoleRepository roles, IUserAccessReadStore users)
{
    public async Task<IReadOnlyList<RoleDto>> Handle(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var all = await roles.ListAsync(cancellationToken);
        var counts = await users.CountUsersPerRoleAsync(cancellationToken);
        return
        [
            .. all.OrderByDescending(r => r.IsSystem)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .Select(r => r.ToDto(counts.GetValueOrDefault(r.Id.Value))),
        ];
    }
}
