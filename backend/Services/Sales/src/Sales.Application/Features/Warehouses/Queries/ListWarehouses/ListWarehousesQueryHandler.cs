namespace Sales.Application.Features.Warehouses.Queries.ListWarehouses;

/// <summary>Handles <see cref="ListWarehousesQuery"/>.</summary>
public sealed class ListWarehousesQueryHandler(IWarehouseReadStore readStore)
{
    public Task<IReadOnlyList<WarehouseDto>> Handle(ListWarehousesQuery query, CancellationToken cancellationToken) =>
        readStore.ListActiveAsync(cancellationToken);
}
