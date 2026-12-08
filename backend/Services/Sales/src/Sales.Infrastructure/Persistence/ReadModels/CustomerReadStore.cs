using Microsoft.EntityFrameworkCore;
using Sales.Application.Features.Customers;
using Sales.Application.Features.Customers.Queries;
using Sales.Domain.Customers;
using Sales.Domain.Warehouses;

namespace Sales.Infrastructure.Persistence.ReadModels;

/// <summary>Read side: no tracking, projects straight to <see cref="CustomerDto"/> (with the default warehouse's name).</summary>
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
        var customers = await query
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerDto>(await ToDtosAsync(customers, cancellationToken), totalCount, page, pageSize);
    }

    public async Task<CustomerDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var customerId = new CustomerId(id);
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken);
        return customer is null ? null : (await ToDtosAsync([customer], cancellationToken))[0];
    }

    // One extra query for the page's warehouses (a handful of rows), instead of a join on nullable typed ids.
    private async Task<IReadOnlyList<CustomerDto>> ToDtosAsync(IReadOnlyList<Customer> customers, CancellationToken cancellationToken)
    {
        var warehouseIds = customers.Where(c => c.DefaultWarehouseId.HasValue).Select(c => c.DefaultWarehouseId!.Value).Distinct().ToList();
        var warehouses = warehouseIds.Count == 0
            ? new Dictionary<WarehouseId, Warehouse>()
            : await db.Warehouses.AsNoTracking().Where(w => warehouseIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, cancellationToken);

        return customers
            .Select(c => c.ToDto(c.DefaultWarehouseId is { } wid ? warehouses.GetValueOrDefault(wid) : null))
            .ToList();
    }
}
