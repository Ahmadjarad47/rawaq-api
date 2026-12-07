using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockMoves.Commands.PostStockMove;

/// <summary>
/// R2 to R6: a manual move (<c>in</c>, <c>out</c> or <c>adjust</c>, where the quantity of an adjust is the new level) on an active item, dated by the user. The item row is locked, the
/// aggregate applies the move (an out above the balance is cut at zero, <c>clamped</c>) and the ledger row is added, in one transaction. There is no If-Match: the row lock orders the moves.
/// </summary>
public sealed record PostStockMoveCommand(Guid ItemId, StockMoveKind? Kind, decimal? Qty, DateOnly? Date, string? Ref, string? Note)
    : ICommand<PostStockMoveResponse>, ITransactionalCommand;
