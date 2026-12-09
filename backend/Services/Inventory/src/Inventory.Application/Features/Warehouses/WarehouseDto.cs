namespace Inventory.Application.Features.Warehouses;

/// <summary>Read model of a warehouse, as returned by the API.</summary>
/// <param name="Version">Send it back with an update (round-2 B-01, optimistic concurrency).</param>
public sealed record WarehouseDto(Guid Id, string Code, string Name, string Location, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc, long Version);

/// <summary>One page of results.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
