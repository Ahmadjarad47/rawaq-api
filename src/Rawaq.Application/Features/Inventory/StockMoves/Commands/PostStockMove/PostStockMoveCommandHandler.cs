using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockMoves.Commands.PostStockMove;

internal sealed class PostStockMoveCommandHandler(IUnitOfWork unitOfWork, StockLedger ledger) : ICommandHandler<PostStockMoveCommand, PostStockMoveResponse>
{
    public async ValueTask<Result<PostStockMoveResponse>> Handle(PostStockMoveCommand command, CancellationToken cancellationToken)
    {
        var items = await ledger.LockAndLoadAsync([command.ItemId], cancellationToken);
        if (!items.TryGetValue(command.ItemId, out var item))
        {
            return StockItemErrors.NotFound;
        }

        // R5: a manual move goes to an active item only.
        if (!item.Active)
        {
            return StockItemErrors.Inactive;
        }

        var posted = ledger.Post(item, command.Kind!.Value, command.Qty!.Value, command.Date!.Value, command.Ref, command.Note, StockMoveSource.Manual, null, clamp: true);
        if (posted.IsFailure)
        {
            return posted.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var move = StockMoveResponse.From(posted.Value.Move, item.Name, item.Unit);
        return new PostStockMoveResponse(move, new StockItemState(item.Id, item.Qty, StockRules.Level(item.Qty, item.MinQty), item.Version), posted.Value.Clamped);
    }
}
