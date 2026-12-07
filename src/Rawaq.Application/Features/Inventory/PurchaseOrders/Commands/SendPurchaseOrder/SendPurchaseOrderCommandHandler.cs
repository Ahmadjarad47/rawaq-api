using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.SendPurchaseOrder;

internal sealed class SendPurchaseOrderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IActivityLog activity, IClock clock)
    : ICommandHandler<SendPurchaseOrderCommand, PoResponse>
{
    public async ValueTask<Result<PoResponse>> Handle(SendPurchaseOrderCommand command, CancellationToken cancellationToken)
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

        if (order.Send(clock.UtcNow) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        activity.Write(ActivityKind.Stock, ActivityTexts.PurchaseOrderSent(order.No, order.Supplier), new ActivitySubject("purchase-orders", order.Id, order.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await PoReader.LoadAsync(db, order.Id, cancellationToken) ?? throw new InvalidOperationException("The purchase order that was just saved is missing.");
    }
}
