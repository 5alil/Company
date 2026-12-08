using AuthZ.Application.Features.UserAccess.Queries;
using AuthZ.Domain.Roles;
using BB.Domain;

namespace AuthZ.Application.Features.Roles.Queries.GetRoleById;

/// <summary>Handles <see cref="GetRoleByIdQuery"/>.</summary>
public sealed class GetRoleByIdQueryHandler(IRoleRepository roles, IUserAccessReadStore users)
{
    public async Task<Result<RoleDto>> Handle(GetRoleByIdQuery query, CancellationToken cancellationToken)
    {
        var id = new RoleId(query.Id);
        var role = await roles.GetByIdAsync(id, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound(id);
        }

        var counts = await users.CountUsersPerRoleAsync(cancellationToken);
        return role.ToDto(counts.GetValueOrDefault(id.Value));
    }
}
