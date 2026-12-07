using BB.Domain;
using Sales.Application.Abstractions;
using Sales.Domain.Customers;

namespace Sales.Application.Features.Customers.Commands.UpdateCustomer;

/// <summary>Handles <see cref="UpdateCustomerCommand"/>.</summary>
public sealed class UpdateCustomerCommandHandler(ICustomerRepository customers, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<CustomerDto>> Handle(UpdateCustomerCommand command, CancellationToken cancellationToken)
    {
        var id = new CustomerId(command.Id);
        var customer = await customers.GetByIdAsync(id, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound(id);
        }

        var updated = customer.Update(command.Name, command.Email, command.Phone, clock.UtcNow);
        if (updated.IsFailure)
        {
            return Result.Failure<CustomerDto>([.. updated.Errors]);
        }

        if (await customers.EmailExistsAsync(customer.Email, excludeId: id, cancellationToken))
        {
            return CustomerErrors.EmailTaken;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }
}
