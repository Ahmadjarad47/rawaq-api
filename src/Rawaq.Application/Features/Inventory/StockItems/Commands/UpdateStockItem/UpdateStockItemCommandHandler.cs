using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Commands.UpdateStockItem;

internal sealed class UpdateStockItemCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IStockLocks locks, CostChangeRecorder costChanges, MarginAlerts marginAlerts)
    : ICommandHandler<UpdateStockItemCommand, StockItemResponse>
{
    public async ValueTask<Result<StockItemResponse>> Handle(UpdateStockItemCommand command, CancellationToken cancellationToken)
    {
        if (command.QtySent)
        {
            return StockItemErrors.QtyNotEditable;
        }

        await locks.LockAsync([command.Id], cancellationToken);
        var item = await db.StockItems.FirstOrDefaultAsync(i => i.Id == command.Id, cancellationToken);
        if (item is null)
        {
            return StockItemErrors.NotFound;
        }

        if (!item.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var draft = command.ToDraft();
        if (StockItem.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureCategoryAsync(draft.Category, item.Category, cancellationToken) is { IsFailure: true } category)
        {
            return category.Error;
        }

        if (await db.EnsureMaterialKeyFreeAsync(draft.MaterialKey, item.Id, cancellationToken) is { IsFailure: true } key)
        {
            return key.Error;
        }

        var oldCost = item.Cost;
        if (item.Update(draft) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        // R9: the price history gets a row in the same transaction, and only when the cost really changed.
        var change = costChanges.Record(item.Id, oldCost, item.Cost, CostChangeSource.Manual);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (change is not null)
        {
            // R11: the lines this change pushed under the margin limit are told to the staff, in the same transaction.
            await marginAlerts.AfterCostChangeAsync(change, item.Name, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return StockItemResponse.From(item) with { CostChanged = change is not null };
    }
}
