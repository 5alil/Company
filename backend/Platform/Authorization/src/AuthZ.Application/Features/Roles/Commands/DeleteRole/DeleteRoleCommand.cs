namespace AuthZ.Application.Features.Roles.Commands.DeleteRole;

/// <summary>Delete a role. Its users lose it, and the permissions no other role of theirs grants.</summary>
public sealed record DeleteRoleCommand(Guid Id);
