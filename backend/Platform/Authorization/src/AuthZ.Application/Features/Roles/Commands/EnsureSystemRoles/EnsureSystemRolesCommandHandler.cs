using AuthZ.Application.Abstractions;
using AuthZ.Application.DomainEventHandlers;
using AuthZ.Application.Seeding;
using AuthZ.Domain.Roles;
using AuthZ.Domain.Roles.ValueObjects;
using AuthZ.Domain.UserAccess;
using BB.Domain;

namespace AuthZ.Application.Features.Roles.Commands.EnsureSystemRoles;

/// <summary>
/// Handles <see cref="EnsureSystemRolesCommand"/>. System roles are kept exactly as defined in <see cref="SystemRoles"/>
/// (their holders get a new snapshot when that changes). Seed roles are only created: once they exist they belong to the
/// admins. Seeded permissions are not checked against the catalog, because services may not have sent their manifests yet.
/// Returns the names of the roles created or changed.
/// </summary>
public sealed class EnsureSystemRolesCommandHandler(
    IRoleRepository roles,
    IUserAccessRepository users,
    PublishEffectivePermissionsSnapshot snapshots,
    AuthorizationSeed seed,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<string>>> Handle(EnsureSystemRolesCommand command, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var touched = new List<string>();
        var errors = new List<Error>();

        foreach (var definition in SystemRoles.All)
        {
            var role = await roles.GetByIdAsync(definition.Id, cancellationToken);
            if (role is null)
            {
                var created = Role.CreateSystem(definition.Id, definition.Name, definition.Description, definition.Permissions, now);
                errors.AddRange(created.Errors);
                if (created.IsSuccess)
                {
                    roles.Add(created.Value);
                    touched.Add(definition.Name);
                }

                continue;
            }

            var synced = role.SyncSystemDefinition(definition.Name, definition.Description, definition.Permissions, now);
            errors.AddRange(synced.Errors);
            if (synced.IsSuccess && synced.Value)
            {
                touched.Add(definition.Name);
                await snapshots.ForUsersAsync(await users.ListByRoleAsync(role.Id, cancellationToken), cancellationToken, [role]);
            }
        }

        foreach (var seedRole in seed.Roles)
        {
            if (await roles.GetByNameAsync(RoleName.Normalize(seedRole.Name), cancellationToken) is not null)
            {
                continue;
            }

            var created = Role.Create(seedRole.Name, seedRole.Description, seedRole.Permissions, now);
            errors.AddRange(created.Errors);
            if (created.IsSuccess)
            {
                roles.Add(created.Value);
                touched.Add(created.Value.Name);
            }
        }

        if (errors.Count > 0)
        {
            return Result.Failure<IReadOnlyList<string>>([.. errors]);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return touched;
    }
}
