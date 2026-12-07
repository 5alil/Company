namespace Inventory.Application.Features.Warehouses.Commands.UpdateWarehouse;

/// <summary>Command: change a warehouse's code, name and location.</summary>
public sealed record UpdateWarehouseCommand(Guid Id, string? Code, string? Name, string? Location);
