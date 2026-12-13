using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.DeleteOrderPayment;

internal sealed class DeleteOrderPaymentCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IClock clock)
    : ICommandHandler<DeleteOrderPaymentCommand, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(DeleteOrderPaymentCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(OrderLocks.For(command.OrderId), cancellationToken);
        var order = await db.Orders.Include(o => o.Payments).FirstOrDefaultAsync(o => o.Id == command.OrderId, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (!order.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (order.RemovePayment(command.PaymentId) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        await db.TouchProjectAsync(order.ProjectId, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OrderReader.LoadAsync(db, order.Id, clock.Today, cancellationToken) ?? throw new InvalidOperationException("The order that was just saved is missing.");
    }
}
