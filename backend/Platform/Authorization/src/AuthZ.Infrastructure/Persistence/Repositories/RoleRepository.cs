using AuthZ.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace AuthZ.Infrastructure.Persistence.Repositories;

/// <summary>Loads whole roles (with their permission codes). Roles are few: id lists are filtered in memory.</summary>
internal sealed class RoleRepository(AuthZDbContext db) : IRoleRepository
{
    public Task<Role?> GetByIdAsync(RoleId id, CancellationToken cancellationToken) =>
        db.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Role>> GetByIdsAsync(IEnumerable<RoleId> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.ToHashSet();
        if (wanted.Count == 0)
        {
            return [];
        }

        return [.. (await db.Roles.ToListAsync(cancellationToken)).Where(r => wanted.Contains(r.Id))];
    }

    public async Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken) => await db.Roles.ToListAsync(cancellationToken);

    public Task<bool> NameExistsAsync(string normalizedName, RoleId? excludeId, CancellationToken cancellationToken)
    {
        var query = db.Roles.Where(r => r.NormalizedName == normalizedName);
        if (excludeId is { } excluded)
        {
            query = query.Where(r => r.Id != excluded);
        }

        return query.AnyAsync(cancellationToken);
    }

    public Task<Role?> GetByNameAsync(string normalizedName, CancellationToken cancellationToken) =>
        db.Roles.FirstOrDefaultAsync(r => r.NormalizedName == normalizedName, cancellationToken);

    public void Add(Role role) => db.Roles.Add(role);

    public void Remove(Role role) => db.Roles.Remove(role);
}
