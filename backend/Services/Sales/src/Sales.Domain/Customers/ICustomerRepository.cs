using Sales.Domain.Shared.ValueObjects;

namespace Sales.Domain.Customers;

/// <summary>Repository for the Customers aggregate.</summary>
public interface ICustomerRepository
{
    Task<Customer?> GetByIdAsync(CustomerId id, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(Email email, CustomerId? excludeId, CancellationToken cancellationToken);

    void Add(Customer customer);

    void Remove(Customer customer);
}
