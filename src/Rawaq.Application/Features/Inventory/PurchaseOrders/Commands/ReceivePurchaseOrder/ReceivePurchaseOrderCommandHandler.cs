using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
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
    IClock clock) : ICommandHandler<ReceivePurchaseOrderCommand, PoResponse>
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
        foreach (var line in order.Lines.OrderBy(l => l.LineNo))
        {
            var posted = ledger.Post(items[line.ItemId], StockMoveKind.In, line.Qty, clock.Today, order.No, null, StockMoveSource.PoReceive, order.Id, clamp: false);
            if (posted.IsFailure)
            {
                return posted.Error;
            }
        }

        activity.Write(ActivityKind.Stock, ActivityTexts.PurchaseOrderReceived(order.No), new ActivitySubject("purchase-orders", order.Id, order.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await PoReader.LoadAsync(db, order.Id, cancellationToken) ?? throw new InvalidOperationException("The purchase order that was just saved is missing.");
    }
}
