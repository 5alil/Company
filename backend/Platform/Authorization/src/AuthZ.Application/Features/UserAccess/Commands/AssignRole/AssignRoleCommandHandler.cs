using AuthZ.Application.Abstractions;
using AuthZ.Application.DomainEventHandlers;
using AuthZ.Application.Features.UserAccess.Queries.GetUserAccess;
using AuthZ.Domain.Roles;
using AuthZ.Domain.UserAccess;
using BB.Application.Security;
using BB.Domain;

namespace AuthZ.Application.Features.UserAccess.Commands.AssignRole;

/// <summary>
/// Handles <see cref="AssignRoleCommand"/>: records who assigned the role, and publishes the user's new snapshot in the
/// same transaction.
/// </summary>
public sealed class AssignRoleCommandHandler(
    IUserAccessRepository users,
    IRoleRepository roles,
    PublishEffectivePermissionsSnapshot snapshots,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<UserAccessDto>> Handle(AssignRoleCommand command, CancellationToken cancellationToken)
    {
        var userId = new UserId(command.UserId);
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return UserAccessErrors.NotFound(userId);
        }

        var roleId = new RoleId(command.RoleId);
        var role = await roles.GetByIdAsync(roleId, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound(roleId);
        }

        if (user.AssignRole(roleId, currentUser.UserId, clock.UtcNow))
        {
            await snapshots.ForUserAsync(user, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await UserAccessView.BuildAsync(user, roles, cancellationToken);
    }
}
