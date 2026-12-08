namespace Inventory.Domain.Warehouses;

/// <summary>Repository for the Warehouses aggregate.</summary>
public interface IWarehouseRepository
{
    Task<Warehouse?> GetByIdAsync(WarehouseId id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, WarehouseId? excludeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Warehouse>> ListAllAsync(CancellationToken cancellationToken);

    void Add(Warehouse warehouse);

    void Remove(Warehouse warehouse);
}
