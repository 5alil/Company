namespace Inventory.Contracts.IntegrationEvents;

/// <summary>
/// A warehouse's code, name or location changed; carries the full new state. Also sent for every warehouse by the
/// "republish" endpoint, so consumers treat it as "create or replace".
/// </summary>
public sealed record WarehouseUpdated(Guid WarehouseId, string Code, string Name, string Location, DateTime OccurredAtUtc);
