namespace Audit.Application.Features.AuditUsers.Queries.ListAuditUsers;

/// <summary>User picker of the "who" filter: users whose user name, display name or email contains <paramref name="Search"/>.</summary>
public sealed record ListAuditUsersQuery(string? Search, int Limit = ListAuditUsersQueryHandler.DefaultLimit);

/// <summary>A user of the picker.</summary>
public sealed record AuditUserDto(Guid Id, string UserName, string DisplayName, string Email, bool IsActive);
