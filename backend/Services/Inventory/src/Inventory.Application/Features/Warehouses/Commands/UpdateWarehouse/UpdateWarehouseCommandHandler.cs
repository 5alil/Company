using BB.Application.Caching;
using BB.Application.Messaging;
using BB.Application.Realtime;
using BB.Domain;
using Inventory.Application.Abstractions;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses.Commands.UpdateWarehouse;

/// <summary>Handles <see cref="UpdateWarehouseCommand"/>. The change and its <c>WarehouseUpdated</c> outbox row are committed together.</summary>
public sealed class UpdateWarehouseCommandHandler(IWarehouseRepository warehouses, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock, ICacheInvalidator cache, IRealtimeNotifier realtime)
{
    public async Task<Result<WarehouseDto>> Handle(UpdateWarehouseCommand command, CancellationToken cancellationToken)
    {
        var id = new WarehouseId(command.Id);
        var warehouse = await warehouses.GetByIdAsync(id, cancellationToken);
        if (warehouse is null)
        {
            return WarehouseErrors.NotFound(id);
        }

        // Optimistic concurrency (round-2 B-01): a form opened before someone else saved gets 409, not a silent overwrite.
        var current = Concurrency.Check(warehouse, command.Version);
        if (current.IsFailure)
        {
            return Result.Failure<WarehouseDto>([.. current.Errors]);
        }

        var updated = warehouse.Update(command.Code, command.Name, command.Location, clock.UtcNow);
        if (updated.IsFailure)
        {
            return Result.Failure<WarehouseDto>([.. updated.Errors]);
        }

        if (await warehouses.CodeExistsAsync(warehouse.Code, excludeId: id, cancellationToken))
        {
            return WarehouseErrors.CodeTaken;
        }

        outbox.EnqueueUpdated(warehouse, clock.UtcNow);
        // Same transaction as the change (outbox): clients refetch only if it was committed.
        realtime.Changed(WarehouseRealtime.Topic, WarehouseRealtime.EntityType, warehouse.Id.Value.ToString(), RealtimeKind.Updated);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        // After the commit, never before (a failed save leaves the cache alone).
        await cache.InvalidateAsync(WarehouseCache.Tag);
        return warehouse.ToDto();
    }
}
