using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.CreateServiceTicket;

internal sealed class CreateServiceTicketCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, ServiceTicketOpener opener)
    : ICommandHandler<CreateServiceTicketCommand, ServiceTicketResponse>
{
    public async ValueTask<Result<ServiceTicketResponse>> Handle(CreateServiceTicketCommand command, CancellationToken cancellationToken)
    {
        var orderId = command.OrderId!.Value;
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new { o.No, o.Status, o.Stage, o.CustomerId }).FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return ServiceTicketErrors.OrderNotFound;
        }

        var hasUnits = await db.DoorUnits.AsNoTracking().AnyAsync(u => u.OrderId == orderId, cancellationToken);
        if (order.Status == OrderStatus.Cancelled || (order.Stage != OrderStages.Installed && !hasUnits))
        {
            return ServiceTicketErrors.OrderNotInstalled;
        }

        if (command.DoorUnitId is { } unitId)
        {
            // One live ticket per door: two requests for one door run one after the other, so the second sees the first.
            await locks.AcquireAsync("service-door:" + unitId, cancellationToken);
            var unit = await db.DoorUnits.AsNoTracking().Where(u => u.Id == unitId).Select(u => new { u.OrderId, u.Active }).FirstOrDefaultAsync(cancellationToken);
            if (unit is null || unit.OrderId != orderId)
            {
                return DoorUnitErrors.NotInOrder;
            }

            if (!unit.Active)
            {
                return DoorUnitErrors.Inactive;
            }

            var live = await db.ServiceTickets.AsNoTracking().Where(t => t.DoorUnitId == unitId && (t.Status == ServiceTicketStatus.Open || t.Status == ServiceTicketStatus.Scheduled))
                .Select(t => t.No).FirstOrDefaultAsync(cancellationToken);
            if (live is not null)
            {
                return ServiceTicketErrors.AlreadyOpen(live);
            }
        }

        var customer = await db.Customers.AsNoTracking().Where(c => c.Id == order.CustomerId).Select(c => new { c.Name, c.Phone }).FirstAsync(cancellationToken);
        var name = string.IsNullOrWhiteSpace(command.ContactName) ? customer.Name : command.ContactName;
        var phone = string.IsNullOrWhiteSpace(command.ContactPhone) ? customer.Phone : command.ContactPhone;
        var opened = await opener.OpenAsync(TicketSource.Staff, orderId, order.No, command.DoorUnitId, name, phone, command.Description, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ServiceTicketReader.LoadAsync(db, opened.Value.Id, cancellationToken) ?? throw new InvalidOperationException("The service ticket that was just saved is missing.");
    }
}
