using BB.Application.Caching;
using BB.Application.Messaging;
using BB.Application.Realtime;
using BB.Domain;
using Inventory.Application.Abstractions;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses.Commands.DeleteWarehouse;

/// <summary>Handles <see cref="DeleteWarehouseCommand"/>. The removal and its <c>WarehouseDeleted</c> outbox row are committed together.</summary>
public sealed class DeleteWarehouseCommandHandler(IWarehouseRepository warehouses, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock, ICacheInvalidator cache, IRealtimeNotifier realtime)
{
    public async Task<Result> Handle(DeleteWarehouseCommand command, CancellationToken cancellationToken)
    {
        var id = new WarehouseId(command.Id);
        var warehouse = await warehouses.GetByIdAsync(id, cancellationToken);
        if (warehouse is null)
        {
            return Result.Failure(WarehouseErrors.NotFound(id));
        }

        warehouses.Remove(warehouse);
        outbox.EnqueueDeleted(warehouse, clock.UtcNow);
        // Same transaction as the change (outbox): clients refetch only if it was committed.
        realtime.Changed(WarehouseRealtime.Topic, WarehouseRealtime.EntityType, warehouse.Id.Value.ToString(), RealtimeKind.Deleted);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        // After the commit, never before (a failed save leaves the cache alone).
        await cache.InvalidateAsync(WarehouseCache.Tag);
        return Result.Success();
    }
}
