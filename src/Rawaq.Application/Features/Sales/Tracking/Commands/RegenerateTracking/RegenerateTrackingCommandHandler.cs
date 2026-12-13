using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.RegenerateTracking;

internal sealed class RegenerateTrackingCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IPublicSiteLinks links, IClock clock, IUserContext user)
    : ICommandHandler<RegenerateTrackingCommand, OrderTrackingResponse>
{
    public async ValueTask<Result<OrderTrackingResponse>> Handle(RegenerateTrackingCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(OrderLocks.For(command.OrderId), cancellationToken);
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == command.OrderId, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (!order.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        order.RegenerateTracking(clock.UtcNow, user.UserId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OrderTrackingReader.LoadAsync(db, links, order.Id, cancellationToken) ?? throw new InvalidOperationException("The order that was just saved is missing.");
    }
}
