using BB.Domain;

namespace AuthZ.Domain.Roles.Events;

/// <summary>Domain event: a permission was added to a role (every user with the role gets it).</summary>
public sealed record PermissionGrantedToRole(RoleId RoleId, string PermissionCode) : IDomainEvent;
