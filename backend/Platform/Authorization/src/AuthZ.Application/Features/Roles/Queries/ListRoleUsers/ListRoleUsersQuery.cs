namespace AuthZ.Application.Features.Roles.Queries.ListRoleUsers;

/// <summary>The users who hold a role.</summary>
public sealed record ListRoleUsersQuery(Guid RoleId);
