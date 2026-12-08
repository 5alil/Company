using Microsoft.EntityFrameworkCore;
using Sales.Domain.Warehouses;

namespace Sales.Infrastructure.Persistence.Repositories;

internal sealed class WarehouseRepository(SalesDbContext db) : IWarehouseRepository
{
    public Task<Warehouse?> GetByIdAsync(WarehouseId id, CancellationToken cancellationToken) =>
        db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, cancellationToken);

    public void Add(Warehouse warehouse) => db.Warehouses.Add(warehouse);
}
