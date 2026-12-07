using BB.Domain;
using Sales.Application.Abstractions;
using Sales.Domain.Customers;

namespace Sales.Application.Features.Customers.Commands.CreateCustomer;

/// <summary>Handles <see cref="CreateCustomerCommand"/>: validates through the aggregate, checks email uniqueness, saves.</summary>
public sealed class CreateCustomerCommandHandler(ICustomerRepository customers, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<CustomerDto>> Handle(CreateCustomerCommand command, CancellationToken cancellationToken)
    {
        var created = Customer.Create(command.Name, command.Email, command.Phone, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<CustomerDto>([.. created.Errors]);
        }

        var customer = created.Value;
        if (await customers.EmailExistsAsync(customer.Email, excludeId: null, cancellationToken))
        {
            return CustomerErrors.EmailTaken;
        }

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }
}
