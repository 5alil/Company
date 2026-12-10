using BB.Application.Paging;

namespace Inventory.Application.Features.Warehouses.Queries;

/// <summary>Read side of warehouses: projects straight to DTOs (no aggregate loading). Implemented in Infrastructure.</summary>
public interface IWarehouseReadStore
{
    Task<PagedResult<WarehouseDto>> ListAsync(string? search, int page, int pageSize, CancellationToken cancellationToken);

    Task<WarehouseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
