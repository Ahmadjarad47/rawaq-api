using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.AddOrderPayment;

internal sealed class AddOrderPaymentCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IActivityLog activity,
    IClock clock,
    IUserContext user,
    INumberAllocator numbers) : ICommandHandler<AddOrderPaymentCommand, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(AddOrderPaymentCommand command, CancellationToken cancellationToken)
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

        // Part 13 R6: the receipt number comes from the counter in this same transaction, so a refused payment gives it back.
        var year = clock.Today.Year;
        var receiptNo = OrderPayment.FormatReceiptNo(year, await numbers.NextAsync(DocumentNumbers.ReceiptScope, (short)year, cancellationToken));
        var added = order.AddPayment(receiptNo, command.Amount!.Value, command.PaidOn!.Value, command.Method!.Value, command.Note, clock.Today, clock.UtcNow, user.UserId);
        if (added.IsFailure)
        {
            return added.Error;
        }

        activity.Write(ActivityKind.Payment, ActivityTexts.PaymentAdded(order.No, added.Value.Amount), new ActivitySubject("orders", order.Id, order.No));
        await db.TouchProjectAsync(order.ProjectId, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OrderReader.LoadAsync(db, order.Id, clock.Today, cancellationToken) ?? throw new InvalidOperationException("The order that was just saved is missing.");
    }
}
