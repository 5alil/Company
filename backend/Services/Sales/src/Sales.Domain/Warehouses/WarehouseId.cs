namespace Sales.Domain.Warehouses;

/// <summary>Identity of a warehouse as Sales knows it: the same value as the warehouse's id in Inventory.</summary>
public readonly record struct WarehouseId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
