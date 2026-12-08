namespace Inventory.Contracts.IntegrationEvents;

/// <summary>A warehouse was registered. Carries the full state, so a consumer needs no call back to Inventory.</summary>
public sealed record WarehouseCreated(Guid WarehouseId, string Code, string Name, string Location, DateTime OccurredAtUtc);
