namespace BB.Application.Paging;

/// <summary>
/// One page of a numbered list (round-3: one type for every service instead of a copy in each). Use it for small
/// lists; a list that grows without bound pages with <see cref="CursorPage{T}"/> instead.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
