using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Common.Pagination;

public static class CursorPagingExtensions
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    /// <summary>
    /// Keyset page over <c>(at DESC, id DESC)</c>: <c>WHERE (at,id) &lt; (@at,@id) ORDER BY at DESC, id DESC LIMIT limit+1</c>.
    /// A malformed cursor is <see cref="CommonErrors.InvalidCursor"/> (400).
    /// </summary>
    public static async Task<Result<CursorPage<T>>> ToCursorPageAsync<T>(
        this IQueryable<T> source,
        string? after,
        int? limit,
        Expression<Func<T, DateTimeOffset>> at,
        Expression<Func<T, Guid>> id,
        CancellationToken cancellationToken)
    {
        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        var query = source;

        if (!string.IsNullOrEmpty(after))
        {
            if (!Cursor.TryDecode(after, out var cursorAt, out var cursorId))
            {
                return CommonErrors.InvalidCursor;
            }

            query = query.Where(Compare(at, id, cursorAt, cursorId, newer: false));
        }

        var rows = await query.OrderByDescending(at).ThenByDescending(id).Take(take + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > take;
        var items = hasMore ? rows.GetRange(0, take) : rows;

        string? next = null;
        if (hasMore)
        {
            var last = items[^1];
            next = Cursor.Encode(at.Compile()(last), id.Compile()(last));
        }

        return new CursorPage<T>(items, next, hasMore);
    }

    /// <summary>
    /// The rows newer than the cursor (a client that already has the newest row asks for what came after it), in the same order
    /// (<c>at DESC, id DESC</c>); at most <paramref name="limit"/> of the newest ones. There is no next cursor: the client reads the
    /// newest cursor again. A malformed cursor is <see cref="CommonErrors.InvalidCursor"/> (400).
    /// </summary>
    public static async Task<Result<CursorPage<T>>> ToNewerPageAsync<T>(
        this IQueryable<T> source,
        string since,
        int? limit,
        Expression<Func<T, DateTimeOffset>> at,
        Expression<Func<T, Guid>> id,
        CancellationToken cancellationToken)
    {
        if (!Cursor.TryDecode(since, out var cursorAt, out var cursorId))
        {
            return CommonErrors.InvalidCursor;
        }

        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        var rows = await source.Where(Compare(at, id, cursorAt, cursorId, newer: true))
            .OrderByDescending(at).ThenByDescending(id).Take(take + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > take;
        return new CursorPage<T>(hasMore ? rows.GetRange(0, take) : rows, null, hasMore);
    }

    /// <summary>Older: x.at &lt; @at OR (x.at = @at AND x.id.CompareTo(@id) &lt; 0). Newer: the same with greater.</summary>
    private static Expression<Func<T, bool>> Compare<T>(
        Expression<Func<T, DateTimeOffset>> at,
        Expression<Func<T, Guid>> id,
        DateTimeOffset cursorAt,
        Guid cursorId,
        bool newer)
    {
        var parameter = at.Parameters[0];
        var idBody = new ParameterReplacer(id.Parameters[0], parameter).Visit(id.Body);

        var earlier = newer ? Expression.GreaterThan(at.Body, Expression.Constant(cursorAt)) : Expression.LessThan(at.Body, Expression.Constant(cursorAt));
        var same = Expression.Equal(at.Body, Expression.Constant(cursorAt));
        var compare = Expression.Call(idBody, typeof(Guid).GetMethod(nameof(Guid.CompareTo), [typeof(Guid)])!, Expression.Constant(cursorId));
        var smaller = newer ? Expression.GreaterThan(compare, Expression.Constant(0)) : Expression.LessThan(compare, Expression.Constant(0));

        return Expression.Lambda<Func<T, bool>>(Expression.OrElse(earlier, Expression.AndAlso(same, smaller)), parameter);
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
