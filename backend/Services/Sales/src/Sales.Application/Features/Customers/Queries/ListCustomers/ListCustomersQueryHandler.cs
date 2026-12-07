namespace Sales.Application.Features.Customers.Queries.ListCustomers;

/// <summary>Handles <see cref="ListCustomersQuery"/>.</summary>
public sealed class ListCustomersQueryHandler(ICustomerReadStore readStore)
{
    public Task<PagedResult<CustomerDto>> Handle(ListCustomersQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, ListCustomersQuery.MaxPageSize);
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        return readStore.ListAsync(search, page, pageSize, cancellationToken);
    }
}
