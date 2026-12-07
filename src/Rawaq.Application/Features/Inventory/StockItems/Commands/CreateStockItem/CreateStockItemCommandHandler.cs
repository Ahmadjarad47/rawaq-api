using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Commands.CreateStockItem;

internal sealed class CreateStockItemCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, StockLedger ledger, IClock clock)
    : ICommandHandler<CreateStockItemCommand, StockItemResponse>
{
    public const string OpeningRef = "OPEN";

    public async ValueTask<Result<StockItemResponse>> Handle(CreateStockItemCommand command, CancellationToken cancellationToken)
    {
        if (command.QtySent)
        {
            return StockItemErrors.QtyNotEditable;
        }

        var created = StockItem.Create(command.ToDraft());
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await db.EnsureCategoryAsync(command.Category, null, cancellationToken) is { IsFailure: true } category)
        {
            return category.Error;
        }

        var item = created.Value;
        if (await db.EnsureMaterialKeyFreeAsync(item.MaterialKey, null, cancellationToken) is { IsFailure: true } key)
        {
            return key.Error;
        }

        db.StockItems.Add(item);

        // R1: the opening balance is a first adjust move, so the ledger explains the balance from the start.
        if (command.OpeningQty is > 0 and var opening)
        {
            var posted = ledger.Post(item, StockMoveKind.Adjust, opening, clock.Today, OpeningRef, null, StockMoveSource.Opening, null, clamp: false);
            if (posted.IsFailure)
            {
                return posted.Error;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return StockItemResponse.From(item);
    }
}
