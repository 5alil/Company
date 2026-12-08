namespace AuthZ.Application.Features.UserAccess.Commands.RemoveRole;

/// <summary>Take a role away from a user. Removing a role the user does not have changes nothing.</summary>
public sealed record RemoveRoleCommand(Guid UserId, Guid RoleId);
