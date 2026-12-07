namespace Rawaq.Application.Features.Inventory.StockMoves.Common;

/// <summary>The item after a move (what the screen needs to refresh the row): the balance, the level and the new ETag.</summary>
public sealed record StockItemState(Guid Id, decimal Qty, string Level, uint Version);
