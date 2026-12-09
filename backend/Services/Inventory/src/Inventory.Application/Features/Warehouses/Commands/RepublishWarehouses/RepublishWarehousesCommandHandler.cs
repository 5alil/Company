using BB.Application.Caching;
using BB.Application.Messaging;
using BB.Application.Realtime;
using Inventory.Application.Abstractions;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses.Commands.RepublishWarehouses;

/// <summary>Handles <see cref="RepublishWarehousesCommand"/>: one outbox row per warehouse, all in one transaction.</summary>
public sealed class RepublishWarehousesCommandHandler(IWarehouseRepository warehouses, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock, ICacheInvalidator cache, IRealtimeNotifier realtime)
{
    /// <returns>How many events were queued.</returns>
    public async Task<int> Handle(RepublishWarehousesCommand command, CancellationToken cancellationToken)
    {
        var all = await warehouses.ListAllAsync(cancellationToken);
        var now = clock.UtcNow;
        foreach (var warehouse in all)
        {
            outbox.EnqueueUpdated(warehouse, now);
        }

        // One message for the whole topic (no entity id), in the same transaction.
        realtime.Changed(WarehouseRealtime.Topic, WarehouseRealtime.EntityType, entityId: null, RealtimeKind.Changed);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        // After the commit, never before (a failed save leaves the cache alone).
        await cache.InvalidateAsync(WarehouseCache.Tag);
        return all.Count;
    }
}
