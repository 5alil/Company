using BB.Domain;
using Sales.Domain.Customers;
using Sales.Domain.Warehouses;

namespace Sales.Application.Features.Customers;

/// <summary>A customer's default warehouse must be one of Sales' warehouse copies that is still active.</summary>
internal static class DefaultWarehouseRule
{
    /// <param name="requestedId">Id from the request (null = no default warehouse).</param>
    /// <param name="currentId">The customer's current value; keeping it unchanged is allowed even if it was deleted since.</param>
    public static async Task<Result<Warehouse?>> CheckAsync(
        IWarehouseRepository warehouses, Guid? requestedId, WarehouseId? currentId, CancellationToken cancellationToken)
    {
        if (requestedId is not { } id)
        {
            return Result.Success<Warehouse?>(null);
        }

        var warehouse = await warehouses.GetByIdAsync(new WarehouseId(id), cancellationToken);
        var unchanged = currentId is { } current && current.Value == id;
        if (warehouse is null || (!warehouse.IsActive && !unchanged))
        {
            return Result.Failure<Warehouse?>(CustomerErrors.DefaultWarehouseUnknown);
        }

        return Result.Success<Warehouse?>(warehouse);
    }
}
