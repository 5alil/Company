using AuthZ.Domain.Roles;

namespace AuthZ.Application.Seeding;

/// <summary>
/// Roles defined in code (docs/AUTH-PLAN.md §7, bootstrapping). They are created and kept in step at every start and
/// cannot be changed or deleted by an admin.
/// </summary>
public static class SystemRoles
{
    /// <summary>
    /// The platform's own administration: users, sessions, catalog, roles, role assignments, and the audit trail (data
    /// changes and security events, docs/AUDIT-PLAN.md §9). No business permission.
    /// </summary>
    public static readonly SystemRoleDefinition PlatformAdministrator = new(
        new RoleId(Guid.Parse("8f6b2f0e-0d1c-4c5e-9a43-5a3c2b7e0001")),
        "Platform Administrator",
        "Manages users, sessions, roles and role assignments, and reads the audit trail. Grants no business permission (Sales, Inventory, ...).",
        [
            "Identity.Users.View",
            "Identity.Users.Manage",
            "Identity.Sessions.Manage",
            "Authorization.Catalog.View",
            "Authorization.Roles.View",
            "Authorization.Roles.Manage",
            "Authorization.UserRoles.Manage",
            "Audit.Records.View",
            "Audit.SecurityEvents.View",
        ]);

    public static IReadOnlyList<SystemRoleDefinition> All { get; } = [PlatformAdministrator];
}

/// <summary>A role defined in code.</summary>
public sealed record SystemRoleDefinition(RoleId Id, string Name, string Description, IReadOnlyList<string> Permissions);
