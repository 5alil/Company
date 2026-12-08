using AuthZ.Domain.Roles;
using AuthZ.Domain.Services;
using UserAccessAggregate = AuthZ.Domain.UserAccess.UserAccess;

namespace AuthZ.Application.Features.UserAccess.Queries.GetUserAccess;

/// <summary>Builds <see cref="UserAccessDto"/>: the user's roles and their effective permissions with the granting roles.</summary>
internal static class UserAccessView
{
    public static async Task<UserAccessDto> BuildAsync(UserAccessAggregate user, IRoleRepository roles, CancellationToken cancellationToken)
    {
        var held = await roles.GetByIdsAsync(user.RoleIds, cancellationToken);
        var byId = held.ToDictionary(r => r.Id);
        var effective = EffectivePermissionsCalculator.CalculateWithSources(user, held);

        return new UserAccessDto(
            user.Id.Value,
            user.UserName,
            user.Email,
            user.DisplayName,
            user.IsActive,
            user.IsExternal,
            [
                .. user.Roles
                    .Where(a => byId.ContainsKey(a.RoleId))
                    .Select(a => (Assignment: a, Role: byId[a.RoleId]))
                    .OrderBy(x => x.Role.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new UserRoleDto(x.Role.Id.Value, x.Role.Name, x.Role.IsSystem, x.Assignment.AssignedBy, x.Assignment.AssignedAtUtc)),
            ],
            [
                .. effective.Select(e => new EffectivePermissionDto(
                    e.Key, [.. e.Value.Select(r => new RoleRefDto(r.Id.Value, r.Name))])),
            ],
            user.PermissionsVersion);
    }
}
