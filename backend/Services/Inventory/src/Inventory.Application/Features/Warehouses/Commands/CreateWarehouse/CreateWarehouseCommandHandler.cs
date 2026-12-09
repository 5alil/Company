using BB.Application.Caching;
using BB.Application.Messaging;
using BB.Domain;
using Inventory.Application.Abstractions;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses.Commands.CreateWarehouse;

/// <summary>
/// Handles <see cref="CreateWarehouseCommand"/>: validates through the aggregate, checks code uniqueness, saves.
/// The warehouse and its <c>WarehouseCreated</c> outbox row are committed together.
/// </summary>
public sealed class CreateWarehouseCommandHandler(IWarehouseRepository warehouses, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock, ICacheInvalidator cache)
{
    public async Task<Result<WarehouseDto>> Handle(CreateWarehouseCommand command, CancellationToken cancellationToken)
    {
        var created = Warehouse.Create(command.Code, command.Name, command.Location, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<WarehouseDto>([.. created.Errors]);
        }

        var warehouse = created.Value;
        if (await warehouses.CodeExistsAsync(warehouse.Code, excludeId: null, cancellationToken))
        {
            return WarehouseErrors.CodeTaken;
        }

        warehouses.Add(warehouse);
        outbox.EnqueueCreated(warehouse, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        // After the commit, never before (a failed save leaves the cache alone).
        await cache.InvalidateAsync(WarehouseCache.Tag);
        return warehouse.ToDto();
    }
}
