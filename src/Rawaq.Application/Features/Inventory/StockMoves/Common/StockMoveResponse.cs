using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockMoves.Common;

/// <summary>
/// A ledger row. <c>Qty</c> is what was typed (the new level for an adjust), <c>Delta</c> the signed change applied, <c>BalanceAfter</c> the balance after it, <c>Date</c> the business
/// date and <c>At</c> the instant it was posted. <c>ItemName</c> and <c>Unit</c> are the item's (for the global ledger).
/// </summary>
public sealed record StockMoveResponse(
    Guid Id,
    Guid ItemId,
    string ItemName,
    string Unit,
    StockMoveKind Kind,
    decimal Qty,
    decimal Delta,
    decimal BalanceAfter,
    DateOnly Date,
    DateTimeOffset At,
    string? Ref,
    string? Note,
    StockMoveSource Source,
    Guid? SourceId,
    Guid? CreatedBy)
{
    public static StockMoveResponse From(StockMove m, string itemName, string unit) => new(
        m.Id, m.ItemId, itemName, unit, m.Kind, m.Qty, m.Delta, m.BalanceAfter, m.OnDate, m.At, m.Ref, m.Note, m.Source, m.SourceId, m.CreatedBy);
}
