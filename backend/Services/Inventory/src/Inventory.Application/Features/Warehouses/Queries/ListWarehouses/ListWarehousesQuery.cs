namespace Inventory.Application.Features.Warehouses.Queries.ListWarehouses;

/// <summary>Query: one page of warehouses, optionally filtered by code, name or location.</summary>
public sealed record ListWarehousesQuery(string? Search, int Page = 1, int PageSize = 10)
{
    public const int MaxPageSize = 100;
}
