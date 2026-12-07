using Rawaq.Domain.Inventory;

namespace Rawaq.Api.Endpoints.Inventory.StockMoves.Common;

/// <summary>The body of a manual move: the item, the kind (<c>in</c>, <c>out</c>, <c>adjust</c>), the quantity (the new level for an adjust), the business date and an optional reference and note.</summary>
public sealed record StockMoveRequest(Guid ItemId, StockMoveKind? Kind, decimal? Qty, DateOnly? Date, string? Ref, string? Note);
