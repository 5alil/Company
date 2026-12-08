using AuthZ.Domain.Roles;
using BB.Domain;

namespace AuthZ.Domain.UserAccess.Events;

/// <summary>Domain event: a role was taken away from a user.</summary>
public sealed record RoleRemovedFromUser(UserId UserId, RoleId RoleId) : IDomainEvent;
