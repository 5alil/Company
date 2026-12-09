using AuthZ.Application.Abstractions;
using AuthZ.Application.DomainEventHandlers;
using AuthZ.Domain.PermissionCatalog;
using AuthZ.Domain.Roles;
using AuthZ.Domain.Roles.Rules;
using AuthZ.Domain.Roles.ValueObjects;
using AuthZ.Domain.UserAccess;
using BB.Domain;

namespace AuthZ.Application.Features.Roles.Commands.UpdateRole;

/// <summary>
/// Handles <see cref="UpdateRoleCommand"/>. When the permissions change, every user holding the role gets a new
/// snapshot in the same transaction, so services apply the change within about a second.
/// </summary>
public sealed class UpdateRoleCommandHandler(
    IRoleRepository roles,
    IPermissionCatalogRepository catalogs,
    IUserAccessRepository users,
    PublishEffectivePermissionsSnapshot snapshots,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<RoleDto>> Handle(UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        var id = new RoleId(command.Id);
        var role = await roles.GetByIdAsync(id, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound(id);
        }

        // Optimistic concurrency (round-2 B-01): a form opened before someone else saved gets 409, not a silent overwrite.
        var current = Concurrency.Check(role, command.Version);
        if (current.IsFailure)
        {
            return Result.Failure<RoleDto>([.. current.Errors]);
        }

        if (role.IsSystem)
        {
            return RoleErrors.SystemRoleReadOnly;
        }

        var catalogErrors = await RolePermissionRules.CheckAgainstCatalogAsync(catalogs, command.Permissions, role.Permissions, cancellationToken);
        if (catalogErrors.Length > 0)
        {
            return Result.Failure<RoleDto>(catalogErrors);
        }

        var unique = RoleNameMustBeUnique.Check(
            await roles.NameExistsAsync(RoleName.Normalize(command.Name), id, cancellationToken));
        if (unique.IsFailure)
        {
            return Result.Failure<RoleDto>([.. unique.Errors]);
        }

        var changed = role.Update(command.Name, command.Description, command.Permissions ?? [], clock.UtcNow);
        if (changed.IsFailure)
        {
            return Result.Failure<RoleDto>([.. changed.Errors]);
        }

        var holders = await users.ListByRoleAsync(id, cancellationToken);
        if (changed.Value)
        {
            await snapshots.ForUsersAsync(holders, cancellationToken, [role]);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return role.ToDto(holders.Count);
    }
}
