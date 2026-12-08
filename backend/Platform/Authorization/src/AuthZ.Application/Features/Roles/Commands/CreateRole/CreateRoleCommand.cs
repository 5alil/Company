namespace AuthZ.Application.Features.Roles.Commands.CreateRole;

/// <summary>Create a role from permissions of the catalog.</summary>
public sealed record CreateRoleCommand(string? Name, string? Description, IReadOnlyList<string>? Permissions);
