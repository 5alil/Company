using Microsoft.EntityFrameworkCore;
using Sales.Application.Features.Warehouses;
using Sales.Application.Features.Warehouses.Queries;

namespace Sales.Infrastructure.Persistence.ReadModels;

/// <summary>Read side of Sales' warehouse copies: no tracking, projects straight to <see cref="WarehouseDto"/>.</summary>
internal sealed class WarehouseReadStore(SalesDbContext db) : IWarehouseReadStore
{
    public async Task<IReadOnlyList<WarehouseDto>> ListActiveAsync(CancellationToken cancellationToken) =>
        await db.Warehouses.AsNoTracking()
            .Where(w => w.IsActive)
            .OrderBy(w => w.Code)
            .Select(w => new WarehouseDto(w.Id.Value, w.Code, w.Name, w.Location, w.SyncedAtUtc))
            .ToListAsync(cancellationToken);
}
