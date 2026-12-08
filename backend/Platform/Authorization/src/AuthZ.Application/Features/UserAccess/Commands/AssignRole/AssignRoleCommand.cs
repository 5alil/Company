namespace AuthZ.Application.Features.UserAccess.Commands.AssignRole;

/// <summary>Give a user a role. Assigning a role the user already has changes nothing.</summary>
public sealed record AssignRoleCommand(Guid UserId, Guid RoleId);
