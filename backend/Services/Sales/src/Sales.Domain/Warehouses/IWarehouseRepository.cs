namespace Sales.Domain.Warehouses;

/// <summary>Repository of Sales' warehouse copies (written only by the Kafka consumer).</summary>
public interface IWarehouseRepository
{
    Task<Warehouse?> GetByIdAsync(WarehouseId id, CancellationToken cancellationToken);

    void Add(Warehouse warehouse);
}
