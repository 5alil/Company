using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Persistence;

/// <summary>IUnitOfWork implementation over IdentityDbContext: one SaveChanges = one transaction.</summary>
internal sealed class UnitOfWork(IdentityDbContext db) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
