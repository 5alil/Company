namespace Inventory.Contracts.IntegrationEvents;

/// <summary>A warehouse was removed from Inventory.</summary>
public sealed record WarehouseDeleted(Guid WarehouseId, string Code, DateTime OccurredAtUtc);
