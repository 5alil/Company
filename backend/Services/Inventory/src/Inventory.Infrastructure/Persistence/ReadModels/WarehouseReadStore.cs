using BB.Application.Paging;
using Inventory.Application.Features.Warehouses.Queries;
using Inventory.Application.Features.Warehouses;
using Inventory.Domain.Warehouses;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Infrastructure.Persistence.ReadModels;

/// <summary>Read side: no tracking, projects straight to <see cref="WarehouseDto"/>.</summary>
internal sealed class WarehouseReadStore(InventoryDbContext db) : IWarehouseReadStore
{
    public async Task<PagedResult<WarehouseDto>> ListAsync(string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Warehouses.AsNoTracking();
        if (search is not null)
        {
            var term = search.ToUpperInvariant();
            query = query.Where(w =>
                w.Code.Contains(term) ||
                w.Name.ToUpper().Contains(term) ||
                w.Location.ToUpper().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(w => w.Code)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(w => new WarehouseDto(w.Id.Value, w.Code, w.Name, w.Location, w.CreatedAtUtc, w.UpdatedAtUtc, w.Version))
            .ToListAsync(cancellationToken);

        return new PagedResult<WarehouseDto>(items, totalCount, page, pageSize);
    }

    public Task<WarehouseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var warehouseId = new WarehouseId(id);
        return db.Warehouses.AsNoTracking()
            .Where(w => w.Id == warehouseId)
            .Select(w => new WarehouseDto(w.Id.Value, w.Code, w.Name, w.Location, w.CreatedAtUtc, w.UpdatedAtUtc, w.Version))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
