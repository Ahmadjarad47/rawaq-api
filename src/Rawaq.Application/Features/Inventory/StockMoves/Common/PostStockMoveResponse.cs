namespace Rawaq.Application.Features.Inventory.StockMoves.Common;

/// <summary>The answer of a manual move: the ledger row, the item after it and whether an out above the balance was cut at zero (R4).</summary>
public sealed record PostStockMoveResponse(StockMoveResponse Move, StockItemState Item, bool Clamped);
