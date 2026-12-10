namespace BB.Application.Paging;

/// <summary>
/// One page of a keyset (cursor) list (round-3 B-02). <see cref="NextCursor"/> is null on the last page; pass it back
/// to get the next one. Each page costs the same however deep it is, unlike OFFSET paging.
/// <see cref="TotalCount"/> is filled only when the caller asked for it, because counting a large table is the
/// expensive part of a list request.
/// </summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor, int? TotalCount);
