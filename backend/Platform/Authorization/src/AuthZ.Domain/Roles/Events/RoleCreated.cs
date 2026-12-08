using BB.Domain;

namespace AuthZ.Domain.Roles.Events;

/// <summary>Domain event: a role was created.</summary>
public sealed record RoleCreated(RoleId RoleId, string Name, bool IsSystem) : IDomainEvent;
