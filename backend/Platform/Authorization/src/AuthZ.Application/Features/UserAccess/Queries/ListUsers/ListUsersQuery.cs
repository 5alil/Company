namespace AuthZ.Application.Features.UserAccess.Queries.ListUsers;

/// <summary>One page of users with their roles (user picker, "users with no role").</summary>
public sealed record ListUsersQuery(string? Search, bool? WithoutRoles, int Page = 1, int PageSize = 10);
