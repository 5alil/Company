using BB.Domain;
using Sales.Application.Abstractions;
using Sales.Domain.Customers;
using Sales.Domain.Warehouses;

namespace Sales.Application.Features.Customers.Commands.CreateCustomer;

/// <summary>
/// Handles <see cref="CreateCustomerCommand"/>: validates through the aggregate, checks the default warehouse
/// (against Sales' Kafka-fed copy) and email uniqueness, saves.
/// </summary>
public sealed class CreateCustomerCommandHandler(
    ICustomerRepository customers, IWarehouseRepository warehouses, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<CustomerDto>> Handle(CreateCustomerCommand command, CancellationToken cancellationToken)
    {
        var warehouseId = command.DefaultWarehouseId is { } id ? new WarehouseId(id) : (WarehouseId?)null;
        var created = Customer.Create(command.Name, command.Email, command.Phone, warehouseId, clock.UtcNow);
        var warehouse = await DefaultWarehouseRule.CheckAsync(warehouses, command.DefaultWarehouseId, currentId: null, cancellationToken);
        if (created.IsFailure || warehouse.IsFailure)
        {
            return Result.Failure<CustomerDto>([.. created.Errors, .. warehouse.Errors]);
        }

        var customer = created.Value;
        if (await customers.EmailExistsAsync(customer.Email, excludeId: null, cancellationToken))
        {
            return CustomerErrors.EmailTaken;
        }

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return customer.ToDto(warehouse.Value);
    }
}
