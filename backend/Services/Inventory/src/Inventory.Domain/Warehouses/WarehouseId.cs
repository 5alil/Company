namespace Inventory.Domain.Warehouses;

/// <summary>Identity of the Warehouse aggregate.</summary>
public readonly record struct WarehouseId(Guid Value)
{
    public static WarehouseId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
