using BB.Application.Paging;
using BB.Domain;

namespace Sales.Application.Features.Customers.Queries.ListCustomers;

/// <summary>Handles <see cref="ListCustomersQuery"/>.</summary>
public sealed class ListCustomersQueryHandler(ICustomerReadStore readStore)
{
    public static readonly Error InvalidCursor = Error.Validation(
        "Customers.Cursor.Invalid", "The cursor is not valid. Start again from the first page.", "cursor");

    public async Task<Result<CursorPage<CustomerDto>>> Handle(ListCustomersQuery query, CancellationToken cancellationToken)
    {
        CustomerCursor? after = null;
        if (!string.IsNullOrEmpty(query.Cursor) && (after = CustomerCursor.TryDecode(query.Cursor)) is null)
        {
            return InvalidCursor;
        }

        var pageSize = Math.Clamp(query.PageSize, 1, ListCustomersQuery.MaxPageSize);
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        return await readStore.ListAsync(search, after, pageSize, query.IncludeTotal, cancellationToken);
    }
}
