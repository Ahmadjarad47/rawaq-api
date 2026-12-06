using Microsoft.EntityFrameworkCore;

namespace Rawaq.Application.Common.Pagination;

/// <summary>Standard paged response: <c>{ items, page, pageSize, total }</c>.</summary>
public sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total)
{
    public bool HasNextPage => Page * PageSize < Total;

    public static async Task<PagedList<T>> CreateAsync(IQueryable<T> query, PageRequest request, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip(request.Skip).Take(request.Take).ToListAsync(cancellationToken);
        return new PagedList<T>(items, Math.Max(request.Page, 1), request.Take, total);
    }
}

/// <summary>Paging input shared by list queries. Page is 1-based, a page size above 200 is clamped (not rejected).</summary>
public sealed record PageRequest(int Page = 1, int PageSize = 50)
{
    public const int MaxPageSize = 200;

    public int Skip => (Math.Max(Page, 1) - 1) * Take;

    public int Take => Math.Clamp(PageSize, 1, MaxPageSize);
}
