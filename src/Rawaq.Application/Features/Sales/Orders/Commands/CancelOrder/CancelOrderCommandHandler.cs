using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.CancelOrder;

internal sealed class CancelOrderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IActivityLog activity, IClock clock, TrackingMessenger tracking)
    : ICommandHandler<CancelOrderCommand, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(OrderLocks.For(command.Id), cancellationToken);
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == command.Id, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (!order.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (order.Cancel(clock.UtcNow) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        await tracking.WithdrawAsync(order.Id, null, cancellationToken);
        activity.Write(ActivityKind.Order, ActivityTexts.OrderCancelled(order.No), new ActivitySubject("orders", order.Id, order.No));
        await db.TouchProjectAsync(order.ProjectId, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OrderReader.LoadAsync(db, order.Id, clock.Today, cancellationToken) ?? throw new InvalidOperationException("The order that was just saved is missing.");
    }
}
