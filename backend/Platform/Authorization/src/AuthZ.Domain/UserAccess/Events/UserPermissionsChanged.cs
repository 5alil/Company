using BB.Domain;

namespace AuthZ.Domain.UserAccess.Events;

/// <summary>Domain event: the effective permissions of a user were recomputed; <paramref name="Version"/> is the new snapshot version.</summary>
public sealed record UserPermissionsChanged(UserId UserId, IReadOnlyList<string> Permissions, long Version) : IDomainEvent;
