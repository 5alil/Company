using Sales.Domain.Customers;

namespace Sales.Application.Features.Customers;

internal static class CustomerMapping
{
    public static CustomerDto ToDto(this Customer customer) =>
        new(customer.Id.Value, customer.Name, customer.Email.Value, customer.Phone, customer.CreatedAtUtc, customer.UpdatedAtUtc);
}
