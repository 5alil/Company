using Microsoft.EntityFrameworkCore;
using Sales.Domain.Customers;
using Sales.Domain.Shared.ValueObjects;

namespace Sales.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository(SalesDbContext db) : ICustomerRepository
{
    public Task<Customer?> GetByIdAsync(CustomerId id, CancellationToken cancellationToken) =>
        db.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> EmailExistsAsync(Email email, CustomerId? excludeId, CancellationToken cancellationToken)
    {
        var query = db.Customers.Where(c => c.Email.Value == email.Value);
        if (excludeId is { } excluded)
        {
            query = query.Where(c => c.Id != excluded);
        }

        return query.AnyAsync(cancellationToken);
    }

    public void Add(Customer customer) => db.Customers.Add(customer);

    public void Remove(Customer customer) => db.Customers.Remove(customer);
}
