using BB.Application.Paging;

namespace AuthZ.Application.Features.UserAccess.Queries;

/// <summary>Read side of users and their roles: projects straight to DTOs. Implemented in Infrastructure.</summary>
public interface IUserAccessReadStore
{
    /// <param name="search">Matches user name, email or display name (case-insensitive).</param>
    /// <param name="withoutRoles">True: only users with no role (waiting for access, e.g. new SSO users). False: only users with a role.</param>
    Task<PagedResult<UserSummaryDto>> ListAsync(string? search, bool? withoutRoles, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserSummaryDto>> ListByRoleAsync(Guid roleId, CancellationToken cancellationToken);

    /// <summary>Number of users per role id (roles nobody holds are left out).</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountUsersPerRoleAsync(CancellationToken cancellationToken);
}
