namespace Sales.Application.Features.Customers.Queries;

/// <summary>Read side of customers: projects straight to DTOs (no aggregate loading). Implemented in Infrastructure.</summary>
public interface ICustomerReadStore
{
    Task<PagedResult<CustomerDto>> ListAsync(string? search, int page, int pageSize, CancellationToken cancellationToken);

    Task<CustomerDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
