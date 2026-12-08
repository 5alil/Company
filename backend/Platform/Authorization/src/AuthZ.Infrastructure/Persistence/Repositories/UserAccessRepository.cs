using AuthZ.Domain.Roles;
using AuthZ.Domain.UserAccess;
using Microsoft.EntityFrameworkCore;
using UserAccessAggregate = AuthZ.Domain.UserAccess.UserAccess;

namespace AuthZ.Infrastructure.Persistence.Repositories;

/// <summary>Loads whole UserAccess aggregates (user copy with role assignments).</summary>
internal sealed class UserAccessRepository(AuthZDbContext db) : IUserAccessRepository
{
    public Task<UserAccessAggregate?> GetByIdAsync(UserId id, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task<IReadOnlyList<UserAccessAggregate>> ListByRoleAsync(RoleId roleId, CancellationToken cancellationToken) =>
        await db.Users.Where(u => u.Roles.Any(r => r.RoleId == roleId)).ToListAsync(cancellationToken);

    public Task<int> CountActiveWithRoleAsync(RoleId roleId, UserId? excludeId, CancellationToken cancellationToken)
    {
        var query = db.Users.Where(u => u.IsActive && u.Roles.Any(r => r.RoleId == roleId));
        if (excludeId is { } excluded)
        {
            query = query.Where(u => u.Id != excluded);
        }

        return query.CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserAccessAggregate>> ListByUserNameAsync(string userName, CancellationToken cancellationToken)
    {
        var upper = userName.Trim().ToUpperInvariant();
        return await db.Users.Where(u => u.UserName.ToUpper() == upper).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserAccessAggregate>> ListWithAccessAsync(CancellationToken cancellationToken) =>
        await db.Users.Where(u => u.Roles.Any() || u.PermissionsVersion > 0).ToListAsync(cancellationToken);

    public void Add(UserAccessAggregate user) => db.Users.Add(user);
}
