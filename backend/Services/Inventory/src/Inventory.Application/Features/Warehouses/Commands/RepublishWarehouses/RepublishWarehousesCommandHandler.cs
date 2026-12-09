using BB.Application.Caching;
using BB.Application.Messaging;
using Inventory.Application.Abstractions;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses.Commands.RepublishWarehouses;

/// <summary>Handles <see cref="RepublishWarehousesCommand"/>: one outbox row per warehouse, all in one transaction.</summary>
public sealed class RepublishWarehousesCommandHandler(IWarehouseRepository warehouses, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock, ICacheInvalidator cache)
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

        await unitOfWork.SaveChangesAsync(cancellationToken);
        // After the commit, never before (a failed save leaves the cache alone).
        await cache.InvalidateAsync(WarehouseCache.Tag);
        return all.Count;
    }
}
