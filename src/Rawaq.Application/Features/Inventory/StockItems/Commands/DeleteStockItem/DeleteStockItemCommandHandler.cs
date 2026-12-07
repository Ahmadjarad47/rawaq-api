using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Usage;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Commands.DeleteStockItem;

internal sealed class DeleteStockItemCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IStockLocks locks,
    IEnumerable<IUsageCounter<StockItem>> counters) : ICommandHandler<DeleteStockItemCommand>
{
    public async ValueTask<Result> Handle(DeleteStockItemCommand command, CancellationToken cancellationToken)
    {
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

        var usage = await UsageCollector.CollectAsync(counters, item, cancellationToken);
        if (usage.Count > 0)
        {
            return StockItemErrors.InUse(usage);
        }

        db.StockItems.Remove(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
