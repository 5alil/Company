namespace Inventory.Application.Features.Warehouses.Commands.UpdateWarehouse;

/// <summary>Command: change a warehouse's code, name and location.</summary>
/// <param name="Version">The version the client read (round-2 B-01); a stale one answers 409.</param>
public sealed record UpdateWarehouseCommand(Guid Id, string? Code, string? Name, string? Location, long? Version = null);
