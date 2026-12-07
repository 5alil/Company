using Sales.Application.Abstractions;

namespace Sales.Infrastructure.Persistence;

/// <summary>IUnitOfWork implementation over SalesDbContext: one SaveChanges = one transaction.</summary>
internal sealed class UnitOfWork(SalesDbContext db) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
