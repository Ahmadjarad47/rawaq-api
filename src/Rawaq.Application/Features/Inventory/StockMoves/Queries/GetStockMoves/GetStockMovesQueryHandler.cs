using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockMoves.Queries.GetStockMoves;

internal sealed class GetStockMovesQueryHandler(IApplicationDbContext db, ICacheService cache) : IQueryHandler<GetStockMovesQuery, CursorPage<StockMoveResponse>>
{
    public async ValueTask<Result<CursorPage<StockMoveResponse>>> Handle(GetStockMovesQuery query, CancellationToken cancellationToken)
    {
        var key = CacheKeys.For(
            "inventory",
            "stock-moves",
            ("item", query.ItemId),
            ("ref", query.Ref),
            ("source", query.Source),
            ("from", query.From),
            ("to", query.To),
            ("after", query.After),
            ("limit", query.Limit));
        IReadOnlyCollection<string> tags = query.ItemId is { } id ? ["stock-moves", $"stock-moves:{id}"] : ["stock-moves"];

        // A malformed cursor is the one error a load can give: it is not stored, the answer is null.
        var page = await cache.GetOrSetConditionalAsync<CursorPage<StockMoveResponse>?>(
            key,
            async token =>
            {
                var loaded = await LoadAsync(query, token);
                return new CacheResult<CursorPage<StockMoveResponse>?>(loaded.IsSuccess ? loaded.Value : null, loaded.IsSuccess);
            },
            tags,
            TimeSpan.FromSeconds(60),
            cancellationToken);

        return page is null ? CommonErrors.InvalidCursor : page;
    }

    private async Task<Result<CursorPage<StockMoveResponse>>> LoadAsync(GetStockMovesQuery query, CancellationToken cancellationToken)
    {
        var moves = db.StockMoves.AsNoTracking();
        if (query.ItemId is { } itemId)
        {
            moves = moves.Where(m => m.ItemId == itemId);
        }

        if (!string.IsNullOrWhiteSpace(query.Ref))
        {
            var reference = query.Ref.Trim();
            moves = moves.Where(m => m.Ref == reference);
        }

        if (!string.IsNullOrEmpty(query.Source))
        {
            var source = Enum.GetValues<StockMoveSource>().Single(s => JsonNamingPolicy.KebabCaseLower.ConvertName(s.ToString()) == query.Source);
            moves = moves.Where(m => m.Source == source);
        }

        if (query.From is { } from)
        {
            var start = KuwaitDays.StartOf(from);
            moves = moves.Where(m => m.At >= start);
        }

        if (query.To is { } to)
        {
            var end = KuwaitDays.EndOf(to);
            moves = moves.Where(m => m.At < end);
        }

        var page = await moves.ToCursorPageAsync(query.After, query.Limit, m => m.At, m => m.Id, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        // One more read for the names of the items on the page.
        var ids = page.Value.Items.Select(m => m.ItemId).Distinct().ToList();
        var names = await db.StockItems.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => new { i.Id, i.Name, i.Unit }).ToDictionaryAsync(i => i.Id, cancellationToken);
        return new CursorPage<StockMoveResponse>(
            [.. page.Value.Items.Select(m => StockMoveResponse.From(m, names[m.ItemId].Name, names[m.ItemId].Unit))],
            page.Value.NextCursor,
            page.Value.HasMore);
    }

}
