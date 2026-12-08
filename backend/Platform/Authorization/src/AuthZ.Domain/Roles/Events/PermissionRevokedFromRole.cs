using BB.Domain;

namespace AuthZ.Domain.Roles.Events;

/// <summary>Domain event: a permission was taken out of a role (every user with the role loses it, unless another role grants it).</summary>
public sealed record PermissionRevokedFromRole(RoleId RoleId, string PermissionCode) : IDomainEvent;
