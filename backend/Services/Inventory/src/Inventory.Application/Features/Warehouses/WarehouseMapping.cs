using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses;

internal static class WarehouseMapping
{
    public static WarehouseDto ToDto(this Warehouse warehouse) =>
        new(warehouse.Id.Value, warehouse.Code, warehouse.Name, warehouse.Location, warehouse.CreatedAtUtc, warehouse.UpdatedAtUtc, warehouse.Version);
}
