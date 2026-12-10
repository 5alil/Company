namespace Sales.Application.Features.Customers.Queries.ListCustomers;

/// <summary>
/// Query: one page of customers, optionally filtered by the start of name, email or phone. <see cref="Cursor"/> is the
/// previous page's <c>NextCursor</c> (null for the first page). <see cref="IncludeTotal"/> asks for the total count,
/// which costs a count over the matching rows: a screen asks for it once per search, not on every page.
/// </summary>
public sealed record ListCustomersQuery(string? Search, string? Cursor = null, int PageSize = 10, bool IncludeTotal = false)
{
    public const int MaxPageSize = 100;
}
