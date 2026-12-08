using Audit.Domain.AuditUsers;
using Microsoft.EntityFrameworkCore;

namespace Audit.Infrastructure.Persistence.Repositories;

internal sealed class AuditUserRepository(AuditDbContext db) : IAuditUserRepository
{
    // Local first: a user registered earlier in the same message scope is found before it is saved.
    public async Task<AuditUser?> GetByIdAsync(AuditUserId id, CancellationToken cancellationToken) =>
        db.Users.Local.FirstOrDefault(u => u.Id == id) ?? await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public void Add(AuditUser user) => db.Users.Add(user);
}
