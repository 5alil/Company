namespace Sales.Application.Features.Customers.Queries.ListCustomers;

/// <summary>Query: one page of customers, optionally filtered by name, email or phone.</summary>
public sealed record ListCustomersQuery(string? Search, int Page = 1, int PageSize = 10)
{
    public const int MaxPageSize = 100;
}
