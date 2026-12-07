using BB.Domain;
using Inventory.Application.Abstractions;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses.Commands.CreateWarehouse;

/// <summary>Handles <see cref="CreateWarehouseCommand"/>: validates through the aggregate, checks code uniqueness, saves.</summary>
public sealed class CreateWarehouseCommandHandler(IWarehouseRepository warehouses, IUnitOfWork unitOfWork, IClock clock)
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
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return warehouse.ToDto();
    }
}
