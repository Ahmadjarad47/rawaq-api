namespace Rawaq.Domain.Inventory;

/// <summary>The kind of a ledger move (kebab-case text in JSON and the database): <c>in</c>, <c>out</c> or <c>adjust</c> (a count: the quantity is the new level).</summary>
public enum StockMoveKind
{
    In = 0,
    Out = 1,
    Adjust = 2,
}
