namespace Rawaq.Application.Common.Pagination;

/// <summary>Keyset page for growing logs: <c>{ items, nextCursor, hasMore }</c>.</summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor, bool HasMore);
