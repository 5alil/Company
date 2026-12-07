using BB.Domain;
using Sales.Application.Abstractions;
using Sales.Domain.Customers;

namespace Sales.Application.Features.Customers.Commands.DeleteCustomer;

/// <summary>Handles <see cref="DeleteCustomerCommand"/>.</summary>
public sealed class DeleteCustomerCommandHandler(ICustomerRepository customers, IUnitOfWork unitOfWork)
{
    public async Task<Result> Handle(DeleteCustomerCommand command, CancellationToken cancellationToken)
    {
        var id = new CustomerId(command.Id);
        var customer = await customers.GetByIdAsync(id, cancellationToken);
        if (customer is null)
        {
            return Result.Failure(CustomerErrors.NotFound(id));
        }

        customers.Remove(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
