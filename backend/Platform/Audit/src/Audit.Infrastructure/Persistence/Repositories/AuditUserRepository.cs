using Audit.Domain.AuditUsers;
using Microsoft.EntityFrameworkCore;

namespace Audit.Infrastructure.Persistence.Repositories;

internal sealed class AuditUserRepository(AuditDbContext db) : IAuditUserRepository
{
    // Local first: a user registered earlier in the same message scope is found before it is saved.
    public async Task<AuditUser?> GetByIdAsync(AuditUserId id, CancellationToken cancellationToken) =>
        db.Users.Local.FirstOrDefault(u => u.Id == id) ?? await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AuditUser>> ListByUserNameAsync(string userName, CancellationToken cancellationToken)
    {
        var term = userName.ToUpperInvariant();
        var stored = await db.Users.Where(u => u.UserName.ToUpper() == term).ToListAsync(cancellationToken);
        var added = db.Users.Local.Where(u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase));
        return [.. stored.Concat(added).DistinctBy(u => u.Id).Where(u => db.Entry(u).State != EntityState.Deleted)];
    }

    public void Add(AuditUser user) => db.Users.Add(user);

    public void Remove(AuditUser user) => db.Users.Remove(user);
}
