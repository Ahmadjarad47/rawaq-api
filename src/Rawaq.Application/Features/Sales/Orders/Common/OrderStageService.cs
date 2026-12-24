using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// <see cref="IOrderStageService"/> (spec 06 section 4.1): the order is locked for the transaction (<c>pg_advisory_xact_lock</c>, the same lock every order
/// command takes, so the load that follows sees the latest version), the aggregate applies R9, and the <c>stage</c> activity line is added. Nothing is saved.
/// The <c>If-Match</c> overload is for the stage endpoint, which has the client's ETag; other parts have none.
/// After a real change every registered <see cref="IOrderStageObserver"/> is called (still inside the caller's transaction, nothing saved).
/// </summary>
internal sealed class OrderStageService(IApplicationDbContext db, IDbLocks locks, IActivityLog activity, IClock clock, IEnumerable<IOrderStageObserver> observers) : IOrderStageService
{
    public Task<Result<StageMove>> MoveAsync(Guid orderId, int targetStage, CancellationToken cancellationToken) =>
        MoveAsync(orderId, targetStage, null, null, cancellationToken);

    public async Task<Result<StageMove>> MoveAsync(Guid orderId, int targetStage, uint? expectedVersion, bool? notifyCustomer, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(OrderLocks.For(orderId), cancellationToken);
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (expectedVersion is { } expected && !order.HasVersion(expected))
        {
            return Error.StaleVersion;
        }

        var (fromStage, fromStatus) = (order.Stage, order.Status);
        if (order.MoveToStage(targetStage, clock.UtcNow, out var changed) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        var move = new StageMove(order.No, fromStage, order.Stage, fromStatus, order.Status, notifyCustomer);
        if (changed)
        {
            var (ar, en) = OrderStages.Name(order.Stage);
            activity.Write(ActivityKind.Stage, ActivityTexts.StageChanged(order.No, ar, en), new ActivitySubject("orders", order.Id, order.No));
            await db.TouchProjectAsync(order.ProjectId, clock.UtcNow, cancellationToken);

            // Every part that reacts to a stage change (part 19 issues the door units at stage 5, part 25 asks for a review) runs here, in the same transaction and without saving.

            foreach (var observer in observers)
            {
                await observer.OnStageChangedAsync(order, move, cancellationToken);
            }
        }

        return move;
    }
}
