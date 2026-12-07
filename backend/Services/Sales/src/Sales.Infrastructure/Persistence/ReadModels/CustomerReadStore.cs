using Microsoft.EntityFrameworkCore;
using Sales.Application.Features.Customers;
using Sales.Application.Features.Customers.Queries;
using Sales.Domain.Customers;

namespace Sales.Infrastructure.Persistence.ReadModels;

/// <summary>Read side: no tracking, projects straight to <see cref="CustomerDto"/>.</summary>
internal sealed class CustomerReadStore(SalesDbContext db) : ICustomerReadStore
{
    public async Task<PagedResult<CustomerDto>> ListAsync(string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Customers.AsNoTracking();
        if (search is not null)
        {
            var term = search.ToUpperInvariant();
            query = query.Where(c =>
                c.Name.ToUpper().Contains(term) ||
                c.Email.Value.ToUpper().Contains(term) ||
                c.Phone.Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CustomerDto(c.Id.Value, c.Name, c.Email.Value, c.Phone, c.CreatedAtUtc, c.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerDto>(items, totalCount, page, pageSize);
    }

    public Task<CustomerDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var customerId = new CustomerId(id);
        return db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new CustomerDto(c.Id.Value, c.Name, c.Email.Value, c.Phone, c.CreatedAtUtc, c.UpdatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
