using BB.Domain;
using Sales.Domain.Customers;

namespace Sales.Application.Features.Customers.Queries.GetCustomerById;

/// <summary>Handles <see cref="GetCustomerByIdQuery"/>.</summary>
public sealed class GetCustomerByIdQueryHandler(ICustomerReadStore readStore)
{
    public async Task<Result<CustomerDto>> Handle(GetCustomerByIdQuery query, CancellationToken cancellationToken)
    {
        var customer = await readStore.GetByIdAsync(query.Id, cancellationToken);
        return customer is null ? CustomerErrors.NotFound(new CustomerId(query.Id)) : customer;
    }
}
