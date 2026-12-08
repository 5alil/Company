namespace Sales.Application.Features.Warehouses.Queries;

/// <summary>Read side of Sales' warehouse copies. Implemented in Infrastructure.</summary>
public interface IWarehouseReadStore
{
    /// <summary>Warehouses that still exist in Inventory, ordered by code.</summary>
    Task<IReadOnlyList<WarehouseDto>> ListActiveAsync(CancellationToken cancellationToken);
}
