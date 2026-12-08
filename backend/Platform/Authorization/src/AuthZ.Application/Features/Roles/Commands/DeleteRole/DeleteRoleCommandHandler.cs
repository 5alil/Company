using AuthZ.Application.Abstractions;
using AuthZ.Application.DomainEventHandlers;
using AuthZ.Domain.Roles;
using AuthZ.Domain.UserAccess;
using BB.Domain;

namespace AuthZ.Application.Features.Roles.Commands.DeleteRole;

/// <summary>Handles <see cref="DeleteRoleCommand"/>: system roles cannot be deleted; holders get a new snapshot.</summary>
public sealed class DeleteRoleCommandHandler(
    IRoleRepository roles, IUserAccessRepository users, PublishEffectivePermissionsSnapshot snapshots, IUnitOfWork unitOfWork)
{
    public async Task<Result> Handle(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        var id = new RoleId(command.Id);
        var role = await roles.GetByIdAsync(id, cancellationToken);
        if (role is null)
        {
            return Result.Failure(RoleErrors.NotFound(id));
        }

        var deletable = role.EnsureCanBeDeleted();
        if (deletable.IsFailure)
        {
            return deletable;
        }

        var holders = await users.ListByRoleAsync(id, cancellationToken);
        foreach (var user in holders)
        {
            user.RemoveRole(id);
        }

        await snapshots.ForUsersAsync(holders, cancellationToken);
        roles.Remove(role);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
