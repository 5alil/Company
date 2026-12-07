using BB.Domain;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses.Queries.GetWarehouseById;

/// <summary>Handles <see cref="GetWarehouseByIdQuery"/>.</summary>
public sealed class GetWarehouseByIdQueryHandler(IWarehouseReadStore readStore)
{
    public async Task<Result<WarehouseDto>> Handle(GetWarehouseByIdQuery query, CancellationToken cancellationToken)
    {
        var warehouse = await readStore.GetByIdAsync(query.Id, cancellationToken);
        return warehouse is null ? WarehouseErrors.NotFound(new WarehouseId(query.Id)) : warehouse;
    }
}
