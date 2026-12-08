namespace Identity.Application.Features.Users.Queries.ListUsers;

/// <summary>Query: one page of users, optionally filtered by text (user name, email, display name) and status.</summary>
public sealed record ListUsersQuery(string? Search, string? Status, int Page = 1, int PageSize = 10)
{
    public const int MaxPageSize = 100;
}
