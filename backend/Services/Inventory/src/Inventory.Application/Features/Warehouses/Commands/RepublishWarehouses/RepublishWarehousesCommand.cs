namespace Inventory.Application.Features.Warehouses.Commands.RepublishWarehouses;

/// <summary>
/// Command: send a <c>WarehouseUpdated</c> event for every warehouse. Lets a consumer that started late (or lost its
/// copy) catch up, e.g. warehouses created before the Kafka integration existed.
/// </summary>
public sealed record RepublishWarehousesCommand;
