using AuthZ.Application.Abstractions;
using AuthZ.Domain.PermissionCatalog;
using AuthZ.Domain.Roles;
using AuthZ.Domain.Roles.Rules;
using AuthZ.Domain.Roles.ValueObjects;
using BB.Domain;

namespace AuthZ.Application.Features.Roles.Commands.CreateRole;

/// <summary>Handles <see cref="CreateRoleCommand"/>. Nobody holds a new role yet, so no snapshot changes.</summary>
public sealed class CreateRoleCommandHandler(IRoleRepository roles, IPermissionCatalogRepository catalogs, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<RoleDto>> Handle(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        var role = Role.Create(command.Name, command.Description, command.Permissions ?? [], clock.UtcNow);
        var catalogErrors = await RolePermissionRules.CheckAgainstCatalogAsync(catalogs, command.Permissions, [], cancellationToken);
        if (role.IsFailure || catalogErrors.Length > 0)
        {
            return Result.Failure<RoleDto>([.. role.Errors, .. catalogErrors]);
        }

        var unique = RoleNameMustBeUnique.Check(
            await roles.NameExistsAsync(RoleName.Normalize(command.Name), excludeId: null, cancellationToken));
        if (unique.IsFailure)
        {
            return Result.Failure<RoleDto>([.. unique.Errors]);
        }

        roles.Add(role.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return role.Value.ToDto(userCount: 0);
    }
}
