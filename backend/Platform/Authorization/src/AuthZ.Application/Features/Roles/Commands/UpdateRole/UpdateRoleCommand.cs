namespace AuthZ.Application.Features.Roles.Commands.UpdateRole;

/// <summary>Replace a role's name, description and permissions.</summary>
/// <param name="Version">The version the client read (round-2 B-01); a stale one answers 409.</param>
public sealed record UpdateRoleCommand(Guid Id, string? Name, string? Description, IReadOnlyList<string>? Permissions, long? Version = null);
