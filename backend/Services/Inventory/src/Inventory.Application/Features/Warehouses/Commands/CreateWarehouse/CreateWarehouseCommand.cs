namespace Inventory.Application.Features.Warehouses.Commands.CreateWarehouse;

/// <summary>Command: register a new warehouse.</summary>
public sealed record CreateWarehouseCommand(string? Code, string? Name, string? Location);
