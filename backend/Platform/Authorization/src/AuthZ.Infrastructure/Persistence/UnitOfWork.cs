using AuthZ.Application.Abstractions;

namespace AuthZ.Infrastructure.Persistence;

/// <summary>IUnitOfWork implementation over AuthZDbContext: one SaveChanges = one transaction (changes + outbox rows).</summary>
internal sealed class UnitOfWork(AuthZDbContext db) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
