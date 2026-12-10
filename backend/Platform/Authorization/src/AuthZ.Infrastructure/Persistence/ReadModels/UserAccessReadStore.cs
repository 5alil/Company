using AuthZ.Application.Features.UserAccess.Queries;
using AuthZ.Application.Features.UserAccess;
using AuthZ.Application.Features;
using AuthZ.Domain.Roles;
using BB.Application.Paging;
using Microsoft.EntityFrameworkCore;
using UserAccessAggregate = AuthZ.Domain.UserAccess.UserAccess;

namespace AuthZ.Infrastructure.Persistence.ReadModels;

/// <summary>Read side of users and their roles: no tracking; role names are joined in memory (roles are few).</summary>
internal sealed class UserAccessReadStore(AuthZDbContext db) : IUserAccessReadStore
{
    public async Task<PagedResult<UserSummaryDto>> ListAsync(
        string? search, bool? withoutRoles, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (search is not null)
        {
            var term = search.ToUpperInvariant();
            query = query.Where(u =>
                u.UserName.ToUpper().Contains(term) ||
                u.Email.ToUpper().Contains(term) ||
                u.DisplayName.ToUpper().Contains(term));
        }

        if (withoutRoles is { } without)
        {
            query = without ? query.Where(u => !u.Roles.Any()) : query.Where(u => u.Roles.Any());
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderBy(u => u.UserName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<UserSummaryDto>(await ToDtosAsync(users, cancellationToken), totalCount, page, pageSize);
    }

    public async Task<IReadOnlyList<UserSummaryDto>> ListByRoleAsync(Guid roleId, CancellationToken cancellationToken)
    {
        var id = new RoleId(roleId);
        var users = await db.Users.AsNoTracking()
            .Where(u => u.Roles.Any(r => r.RoleId == id))
            .OrderBy(u => u.UserName)
            .ToListAsync(cancellationToken);
        return await ToDtosAsync(users, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountUsersPerRoleAsync(CancellationToken cancellationToken)
    {
        var counts = await db.Users.AsNoTracking()
            .SelectMany(u => u.Roles)
            .GroupBy(r => r.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return counts.ToDictionary(c => c.RoleId.Value, c => c.Count);
    }

    private async Task<IReadOnlyList<UserSummaryDto>> ToDtosAsync(List<UserAccessAggregate> users, CancellationToken cancellationToken)
    {
        if (users.Count == 0)
        {
            return [];
        }

        var names = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
        return
        [
            .. users.Select(u => new UserSummaryDto(
                u.Id.Value,
                u.UserName,
                u.Email,
                u.DisplayName,
                u.IsActive,
                u.IsExternal,
                [
                    .. u.Roles
                        .Where(r => names.ContainsKey(r.RoleId))
                        .Select(r => new RoleRefDto(r.RoleId.Value, names[r.RoleId]))
                        .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
                ])),
        ];
    }
}
