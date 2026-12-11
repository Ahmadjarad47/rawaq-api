using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.ReceivePurchaseOrder;

internal sealed class ReceivePurchaseOrderCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    StockLedger ledger,
    IActivityLog activity,
    IClock clock,
    CostChangeRecorder costChanges,
    MarginAlerts marginAlerts) : ICommandHandler<ReceivePurchaseOrderCommand, PoResponse>
{
    public async ValueTask<Result<PoResponse>> Handle(ReceivePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(PoLocks.For(command.Id), cancellationToken);
        var order = await db.PurchaseOrders.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);
        if (order is null)
        {
            return PurchaseOrderErrors.NotFound;
        }

        if (!order.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (order.Receive(clock.UtcNow) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        // R6: the items are locked in id order before they are read. A stopped item still receives what was bought.
        var items = await ledger.LockAndLoadAsync(order.Lines.Select(l => l.ItemId), cancellationToken);
        var fromReceipt = await db.AppSettings.AsNoTracking().Select(s => s.CostFromReceipt).FirstOrDefaultAsync(cancellationToken);
        var changes = new List<(CostChange Change, string ItemName)>();
        foreach (var line in order.Lines.OrderBy(l => l.LineNo))
        {
            var item = items[line.ItemId];
            var posted = ledger.Post(item, StockMoveKind.In, line.Qty, clock.Today, order.No, null, StockMoveSource.PoReceive, order.Id, clamp: false);
            if (posted.IsFailure)
            {
                return posted.Error;
            }

            // R10: the cost of the item becomes the price of the line (the last purchase price), when that differs and is above zero.
            if (fromReceipt && line.UnitCost > 0 && line.UnitCost != item.Cost)
            {
                var oldCost = item.Cost;
                if (item.SetCost(line.UnitCost) is { IsFailure: true } invalidCost)
                {
                    return invalidCost.Error;
                }

                if (costChanges.Record(item.Id, oldCost, item.Cost, CostChangeSource.PoReceive, order.Id, order.No) is { } change)
                {
                    changes.Add((change, item.Name));
                }
            }
        }

        activity.Write(ActivityKind.Stock, ActivityTexts.PurchaseOrderReceived(order.No), new ActivitySubject("purchase-orders", order.Id, order.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (changes.Count > 0)
        {
            // R11: one notification per material whose new price pushed lines under the margin limit.
            foreach (var (change, name) in changes)
            {
                await marginAlerts.AfterCostChangeAsync(change, name, cancellationToken);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var response = await PoReader.LoadAsync(db, order.Id, cancellationToken) ?? throw new InvalidOperationException("The purchase order that was just saved is missing.");
        return response with { CostChanged = changes.Count > 0 };
    }
}
