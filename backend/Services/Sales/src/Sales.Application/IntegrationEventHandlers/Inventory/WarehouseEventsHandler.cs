using Inventory.Contracts.IntegrationEvents;
using Sales.Application.Abstractions;
using Sales.Domain.Warehouses;

namespace Sales.Application.IntegrationEventHandlers.Inventory;

/// <summary>
/// Keeps Sales' warehouse copies in step with Inventory's warehouse events (topic <c>inventory.warehouses.v1</c>).
/// Called by the Kafka consumer, which saves the changes together with its inbox row: do not call SaveChanges here.
/// </summary>
public sealed class WarehouseEventsHandler(IWarehouseRepository warehouses, IClock clock)
{
    public Task Handle(WarehouseCreated e, CancellationToken cancellationToken) =>
        UpsertAsync(e.WarehouseId, e.Code, e.Name, e.Location, e.OccurredAtUtc, cancellationToken);

    /// <summary>Also the "republish" snapshot: creates the copy if Sales has never seen this warehouse.</summary>
    public Task Handle(WarehouseUpdated e, CancellationToken cancellationToken) =>
        UpsertAsync(e.WarehouseId, e.Code, e.Name, e.Location, e.OccurredAtUtc, cancellationToken);

    public async Task Handle(WarehouseDeleted e, CancellationToken cancellationToken)
    {
        var warehouse = await warehouses.GetByIdAsync(new WarehouseId(e.WarehouseId), cancellationToken);
        warehouse?.MarkRemoved(e.OccurredAtUtc, clock.UtcNow);
    }

    private async Task UpsertAsync(Guid id, string code, string name, string location, DateTime occurredAtUtc, CancellationToken cancellationToken)
    {
        var warehouseId = new WarehouseId(id);
        var warehouse = await warehouses.GetByIdAsync(warehouseId, cancellationToken);
        if (warehouse is null)
        {
            warehouses.Add(Warehouse.FromInventory(warehouseId, code, name, location, occurredAtUtc, clock.UtcNow));
        }
        else
        {
            warehouse.ApplyChange(code, name, location, occurredAtUtc, clock.UtcNow);
        }
    }
}
