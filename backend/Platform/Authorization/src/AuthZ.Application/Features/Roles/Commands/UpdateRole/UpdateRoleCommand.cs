namespace AuthZ.Application.Features.Roles.Commands.UpdateRole;

/// <summary>Replace a role's name, description and permissions.</summary>
public sealed record UpdateRoleCommand(Guid Id, string? Name, string? Description, IReadOnlyList<string>? Permissions);
