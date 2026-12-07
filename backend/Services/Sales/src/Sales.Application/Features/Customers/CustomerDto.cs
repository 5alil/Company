namespace Sales.Application.Features.Customers;

/// <summary>Read model of a customer, as returned by the API.</summary>
public sealed record CustomerDto(Guid Id, string Name, string Email, string Phone, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

/// <summary>One page of results.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
