using AuthZ.Domain.Roles;
using BB.Domain;

namespace AuthZ.Domain.UserAccess.Events;

/// <summary>Domain event: a role was assigned to a user.</summary>
public sealed record RoleAssignedToUser(UserId UserId, RoleId RoleId, Guid? AssignedBy) : IDomainEvent;
