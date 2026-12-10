using BB.Application.Paging;
using Identity.Application.Abstractions;
using Identity.Domain.Users.Enums;

namespace Identity.Application.Features.Users.Queries.ListUsers;

/// <summary>Handles <see cref="ListUsersQuery"/>. An unknown status filter is ignored.</summary>
public sealed class ListUsersQueryHandler(IUserReadStore readStore, IClock clock)
{
    public Task<PagedResult<UserDto>> Handle(ListUsersQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, ListUsersQuery.MaxPageSize);
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var status = Enum.TryParse<UserStatus>(query.Status, ignoreCase: true, out var parsed) ? parsed.ToString() : null;
        return readStore.ListAsync(search, status, page, pageSize, clock.UtcNow, cancellationToken);
    }
}
