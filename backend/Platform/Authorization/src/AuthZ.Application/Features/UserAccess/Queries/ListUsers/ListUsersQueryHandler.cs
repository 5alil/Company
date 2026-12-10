using BB.Application.Paging;

namespace AuthZ.Application.Features.UserAccess.Queries.ListUsers;

/// <summary>Handles <see cref="ListUsersQuery"/>: page and size are clamped (size 1-100), search is trimmed.</summary>
public sealed class ListUsersQueryHandler(IUserAccessReadStore users)
{
    public Task<PagedResult<UserSummaryDto>> Handle(ListUsersQuery query, CancellationToken cancellationToken)
    {
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        return users.ListAsync(search, query.WithoutRoles, Math.Max(1, query.Page), Math.Clamp(query.PageSize, 1, 100), cancellationToken);
    }
}
