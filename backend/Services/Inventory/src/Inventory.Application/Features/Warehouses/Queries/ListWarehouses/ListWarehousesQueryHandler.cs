using BB.Application.Paging;

namespace Inventory.Application.Features.Warehouses.Queries.ListWarehouses;

/// <summary>Handles <see cref="ListWarehousesQuery"/>.</summary>
public sealed class ListWarehousesQueryHandler(IWarehouseReadStore readStore)
{
    public Task<PagedResult<WarehouseDto>> Handle(ListWarehousesQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, ListWarehousesQuery.MaxPageSize);
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        return readStore.ListAsync(search, page, pageSize, cancellationToken);
    }
}
