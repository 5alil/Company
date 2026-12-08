namespace Sales.Application.Features.Warehouses;

/// <summary>A warehouse a customer can pick, from Sales' copy of Inventory's warehouses.</summary>
/// <param name="SyncedAtUtc">When the copy last changed from a Kafka event.</param>
public sealed record WarehouseDto(Guid Id, string Code, string Name, string Location, DateTime SyncedAtUtc);
