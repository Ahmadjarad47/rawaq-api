using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockMoves.Common;

/// <summary>
/// The one way balances change (spec 07 R6): <see cref="LockAndLoadAsync"/> takes the row locks of every item the command will touch in ascending id order and loads them
/// (so what the command reads is the latest committed balance), then <see cref="Post"/> applies a move to the item (the aggregate's rule) and adds the ledger row.
/// Nothing is saved: the caller is an <c>ITransactionalCommand</c> and saves once. The lock must come before anything loads the items.
/// </summary>
internal sealed class StockLedger(IApplicationDbContext db, IStockLocks locks, IClock clock, IUserContext user)
{
    public async Task<Dictionary<Guid, StockItem>> LockAndLoadAsync(IEnumerable<Guid> itemIds, CancellationToken cancellationToken)
    {
        var ids = itemIds.Distinct().ToList();
        await locks.LockAsync(ids, cancellationToken);
        return await db.StockItems.Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);
    }

    /// <summary>Posts a move today (Kuwait) and adds its ledger row. <paramref name="clamp"/> cuts a manual out at zero (R4); a voucher is strict.</summary>
    public Result<StockPosting> Post(
        StockItem item,
        StockMoveKind kind,
        decimal qty,
        DateOnly onDate,
        string? reference,
        string? note,
        StockMoveSource source,
        Guid? sourceId,
        bool clamp)
    {
        var posted = item.Post(kind, qty, onDate, clock.Today, reference, note, source, sourceId, clock.UtcNow, user.UserId, clamp);
        if (posted.IsSuccess)
        {
            db.StockMoves.Add(posted.Value.Move);
        }

        return posted;
    }
}
