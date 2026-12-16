using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Usage;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.DeleteOrder;

internal sealed class DeleteOrderCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IClock clock,
    IEnumerable<IUsageCounter<Order>> counters) : ICommandHandler<DeleteOrderCommand>
{
    public async ValueTask<Result> Handle(DeleteOrderCommand command, CancellationToken cancellationToken)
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

        if (order.CanDelete() is { IsFailure: true } payments)
        {
            return payments;
        }

        var usage = await UsageCollector.CollectAsync(counters, order, cancellationToken);
        if (usage.Count > 0)
        {
            return OrderErrors.InUse(usage);
        }

        // An order that came from a quote lets that quote go back to contacted in the same save.
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.OrderId == order.Id, cancellationToken);
        quote?.ReleaseOrder(clock.UtcNow, order.TrackingToken);

        db.Orders.Remove(order);
        await db.TouchProjectAsync(order.ProjectId, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
