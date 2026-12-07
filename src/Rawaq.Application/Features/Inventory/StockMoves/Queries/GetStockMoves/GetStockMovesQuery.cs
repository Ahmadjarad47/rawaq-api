using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Inventory.StockMoves.Common;

namespace Rawaq.Application.Features.Inventory.StockMoves.Queries.GetStockMoves;

/// <summary>
/// The ledger, newest first, by cursor (<c>at DESC, id DESC</c>). Filters: <c>ItemId</c> (one item's history), <c>Ref</c> (exact reference), <c>Source</c> (<c>manual</c>, <c>opening</c>,
/// <c>voucher-issue</c>, <c>voucher-cancel</c>, <c>po-receive</c>), <c>From</c> and <c>To</c> (Kuwait days, inclusive, on the posting time). <c>Limit</c> is 50 by default (200 at most),
/// <c>After</c> is the cursor of the last row of the previous page. Cached 60 seconds under <c>stock-moves</c> (and <c>stock-moves:{itemId}</c> for one item).
/// </summary>
public sealed record GetStockMovesQuery(Guid? ItemId, string? Ref, string? Source, DateOnly? From, DateOnly? To, string? After, int? Limit)
    : IQuery<CursorPage<StockMoveResponse>>
{
    public static readonly IReadOnlyList<string> Sources = ["manual", "opening", "voucher-issue", "voucher-cancel", "po-receive"];
}
