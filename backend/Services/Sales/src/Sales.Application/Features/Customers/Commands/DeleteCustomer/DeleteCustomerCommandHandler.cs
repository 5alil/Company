using BB.Application.Caching;
using BB.Domain;
using Sales.Application.Abstractions;
using Sales.Domain.Customers;

namespace Sales.Application.Features.Customers.Commands.DeleteCustomer;

/// <summary>Handles <see cref="DeleteCustomerCommand"/>.</summary>
public sealed class DeleteCustomerCommandHandler(ICustomerRepository customers, IUnitOfWork unitOfWork, ICacheInvalidator cache)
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
        // After the commit (caching rule 2): every pod drops its cached copy through the backplane.
        await cache.InvalidateAsync(CustomerCache.TagFor(command.Id));
        return Result.Success();
    }
}
