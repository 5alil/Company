namespace Inventory.Application.Features.Warehouses;

/// <summary>Read model of a warehouse, as returned by the API.</summary>
public sealed record WarehouseDto(Guid Id, string Code, string Name, string Location, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

/// <summary>One page of results.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
