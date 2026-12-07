using Inventory.Application.Abstractions;

namespace Inventory.Infrastructure.Persistence;

/// <summary>IUnitOfWork implementation over InventoryDbContext: one SaveChanges = one transaction.</summary>
internal sealed class UnitOfWork(InventoryDbContext db) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
