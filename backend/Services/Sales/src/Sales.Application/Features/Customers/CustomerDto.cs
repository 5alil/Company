namespace Sales.Application.Features.Customers;

/// <summary>Read model of a customer, as returned by the API.</summary>
/// <param name="DefaultWarehouseId">Optional default warehouse (Sales' copy of an Inventory warehouse).</param>
/// <param name="DefaultWarehouseName">"CODE - Name" of that warehouse, or null when none is set.</param>
/// <param name="DefaultWarehouseActive">False when Inventory has since deleted that warehouse; null when none is set.</param>
/// <param name="Version">Send it back with an update (round-2 B-01, optimistic concurrency).</param>
public sealed record CustomerDto(
    Guid Id,
    string Name,
    string Email,
    string Phone,
    Guid? DefaultWarehouseId,
    string? DefaultWarehouseName,
    bool? DefaultWarehouseActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    long Version);

/// <summary>One page of results.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
