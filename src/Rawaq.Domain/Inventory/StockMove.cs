using Rawaq.Domain.Common;

namespace Rawaq.Domain.Inventory;

/// <summary>
/// A row of the stock ledger (<c>inventory.stock_moves</c>, spec 07): append only, never edited or deleted. <c>Qty</c> is what the user typed (the new level
/// for an adjust), <c>Delta</c> the signed change really applied to the balance, <c>BalanceAfter</c> the balance after it. For every item the balance equals the sum of
/// its deltas. It is an <see cref="Entity"/> (not auditable): the ledger is its own trail, and each move is one SSE event.
/// </summary>
public sealed class StockMove : Entity
{
    public const int RefMaxLength = 40;
    public const int NoteMaxLength = 200;

    internal StockMove(
        Guid itemId, StockMoveKind kind, decimal qty, decimal delta, decimal balanceAfter, DateOnly onDate, DateTimeOffset at,
        string? reference, string? note, StockMoveSource source, Guid? sourceId, Guid? createdBy)
    {
        ItemId = itemId;
        Kind = kind;
        Qty = qty;
        Delta = delta;
        BalanceAfter = balanceAfter;
        OnDate = onDate;
        At = at;
        Ref = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        Source = source;
        SourceId = sourceId;
        CreatedBy = createdBy;
    }

    private StockMove()
    {
    }

    public Guid ItemId { get; private set; }

    public StockMoveKind Kind { get; private set; }

    public decimal Qty { get; private set; }

    public decimal Delta { get; private set; }

    public decimal BalanceAfter { get; private set; }

    /// <summary>The business date the user picked, apart from <see cref="At"/>, the instant it was posted (the ledger order).</summary>
    public DateOnly OnDate { get; private set; }

    public DateTimeOffset At { get; private set; }

    public string? Ref { get; private set; }

    public string? Note { get; private set; }

    public StockMoveSource Source { get; private set; }

    public Guid? SourceId { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
