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

namespace Rawaq.Application.Features.Sales.Orders.Commands.IssueInvoice;

internal sealed class IssueInvoiceCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IActivityLog activity,
    IClock clock,
    IUserContext user,
    INumberAllocator numbers) : ICommandHandler<IssueInvoiceCommand, IssueInvoiceResponse>
{
    public async ValueTask<Result<IssueInvoiceResponse>> Handle(IssueInvoiceCommand command, CancellationToken cancellationToken)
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

        // R1: an order that has its number answers with it and takes no new one.
        if (order.InvoiceNo is { } existing)
        {
            return new IssueInvoiceResponse(existing, order.InvoicedAt!.Value, order.Version);
        }

        if (order.CanIssueInvoice() is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        var year = clock.Today.Year;
        var invoiceNo = Order.FormatInvoiceNo(year, await numbers.NextAsync(DocumentNumbers.InvoiceScope, (short)year, cancellationToken));
        if (order.IssueInvoice(invoiceNo, clock.UtcNow, user.UserId, out _) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        activity.Write(ActivityKind.Order, ActivityTexts.InvoiceIssued(order.No, invoiceNo), new ActivitySubject("orders", order.Id, order.No));
        await db.TouchProjectAsync(order.ProjectId, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new IssueInvoiceResponse(invoiceNo, order.InvoicedAt!.Value, order.Version);
    }
}
