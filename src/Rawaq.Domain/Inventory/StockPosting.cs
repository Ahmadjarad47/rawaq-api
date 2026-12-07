namespace Rawaq.Domain.Inventory;

/// <summary>The outcome of posting a move: the ledger row and whether a manual out was cut at zero (R4).</summary>
public sealed record StockPosting(StockMove Move, bool Clamped);
