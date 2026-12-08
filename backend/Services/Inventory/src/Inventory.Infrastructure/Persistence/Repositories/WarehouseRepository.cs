using Inventory.Domain.Warehouses;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Infrastructure.Persistence.Repositories;

internal sealed class WarehouseRepository(InventoryDbContext db) : IWarehouseRepository
{
    public Task<Warehouse?> GetByIdAsync(WarehouseId id, CancellationToken cancellationToken) =>
        db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, WarehouseId? excludeId, CancellationToken cancellationToken)
    {
        var query = db.Warehouses.Where(w => w.Code == code);
        if (excludeId is { } excluded)
        {
            query = query.Where(w => w.Id != excluded);
        }

        return query.AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Warehouse>> ListAllAsync(CancellationToken cancellationToken) =>
        await db.Warehouses.OrderBy(w => w.Code).ToListAsync(cancellationToken);

    public void Add(Warehouse warehouse) => db.Warehouses.Add(warehouse);

    public void Remove(Warehouse warehouse) => db.Warehouses.Remove(warehouse);
}
