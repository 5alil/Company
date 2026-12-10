using BB.Application.Caching;
using BB.Domain;
using Sales.Application.Abstractions;
using Sales.Domain.Customers;
using Sales.Domain.Warehouses;

namespace Sales.Application.Features.Customers.Commands.UpdateCustomer;

/// <summary>Handles <see cref="UpdateCustomerCommand"/>.</summary>
public sealed class UpdateCustomerCommandHandler(
    ICustomerRepository customers, IWarehouseRepository warehouses, IUnitOfWork unitOfWork, IClock clock, ICacheInvalidator cache)
{
    public async Task<Result<CustomerDto>> Handle(UpdateCustomerCommand command, CancellationToken cancellationToken)
    {
        var id = new CustomerId(command.Id);
        var customer = await customers.GetByIdAsync(id, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound(id);
        }

        // Optimistic concurrency (round-2 B-01): a form opened before someone else saved gets 409, not a silent overwrite.
        var current = Concurrency.Check(customer, command.Version);
        if (current.IsFailure)
        {
            return Result.Failure<CustomerDto>([.. current.Errors]);
        }

        var warehouse = await DefaultWarehouseRule.CheckAsync(warehouses, command.DefaultWarehouseId, customer.DefaultWarehouseId, cancellationToken);
        var warehouseId = command.DefaultWarehouseId is { } wid ? new WarehouseId(wid) : (WarehouseId?)null;
        var updated = customer.Update(command.Name, command.Email, command.Phone, warehouseId, clock.UtcNow);
        if (updated.IsFailure || warehouse.IsFailure)
        {
            return Result.Failure<CustomerDto>([.. updated.Errors, .. warehouse.Errors]);
        }

        if (await customers.EmailExistsAsync(customer.Email, excludeId: id, cancellationToken))
        {
            return CustomerErrors.EmailTaken;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        // After the commit (caching rule 2): every pod drops its cached copy through the backplane.
        await cache.InvalidateAsync(CustomerCache.TagFor(command.Id));
        return customer.ToDto(warehouse.Value);
    }
}
