using AuthZ.Application.Abstractions;
using AuthZ.Application.DomainEventHandlers;
using AuthZ.Application.Features.UserAccess.Queries.GetUserAccess;
using AuthZ.Application.Seeding;
using AuthZ.Domain.Roles;
using AuthZ.Domain.UserAccess;
using BB.Domain;

namespace AuthZ.Application.Features.UserAccess.Commands.RemoveRole;

/// <summary>
/// Handles <see cref="RemoveRoleCommand"/>: the user's new snapshot goes out in the same transaction. The last active
/// holder of "Platform Administrator" keeps it, so the platform always has someone who can manage access.
/// </summary>
public sealed class RemoveRoleCommandHandler(
    IUserAccessRepository users,
    IRoleRepository roles,
    PublishEffectivePermissionsSnapshot snapshots,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<UserAccessDto>> Handle(RemoveRoleCommand command, CancellationToken cancellationToken)
    {
        var userId = new UserId(command.UserId);
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return UserAccessErrors.NotFound(userId);
        }

        var roleId = new RoleId(command.RoleId);
        if (roleId == SystemRoles.PlatformAdministrator.Id
            && user.IsActive
            && user.HasRole(roleId)
            && await users.CountActiveWithRoleAsync(roleId, userId, cancellationToken) == 0)
        {
            return UserAccessErrors.LastAdministrator;
        }

        if (user.RemoveRole(roleId))
        {
            await snapshots.ForUserAsync(user, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await UserAccessView.BuildAsync(user, roles, cancellationToken);
    }
}
