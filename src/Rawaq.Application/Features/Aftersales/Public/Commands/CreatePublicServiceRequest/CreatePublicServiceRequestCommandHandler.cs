using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Public.Commands.CreatePublicServiceRequest;

internal sealed class CreatePublicServiceRequestCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, ServiceTicketOpener opener, INotifier notifier, IClock clock)
    : ICommandHandler<CreatePublicServiceRequestCommand, PublicServiceRequestResponse>
{
    public async ValueTask<Result<PublicServiceRequestResponse>> Handle(CreatePublicServiceRequestCommand command, CancellationToken cancellationToken)
    {
        if (!PublicDoorToken.IsWellFormed(command.Token))
        {
            return DoorUnitErrors.NotFound;
        }

        var token = command.Token;
        var unit = await (from u in db.DoorUnits.AsNoTracking()
                          where u.PublicToken == token
                          join o in db.Orders.AsNoTracking() on u.OrderId equals o.Id
                          select new { u.Id, u.Code, u.OrderId, u.Active, OrderNo = o.No, Cancelled = o.Status == OrderStatus.Cancelled }).FirstOrDefaultAsync(cancellationToken);
        if (unit is null)
        {
            return DoorUnitErrors.NotFound;
        }

        if (!unit.Active)
        {
            return DoorUnitErrors.Inactive;
        }

        if (unit.Cancelled)
        {
            return DoorUnitErrors.OrderCancelled;
        }

        // R7 before anything is written, also for a repeated request.
        if (ServiceTicket.Validate(command.Name, command.Phone, command.Description) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        // Two requests for one door (a double tap) run one after the other, so the second finds the first (one live ticket per door).
        await locks.AcquireAsync("service-door:" + unit.Id, cancellationToken);
        var unitId = unit.Id;

        // R22: the door may have been taken out of service while this request waited for the lock.
        if (!await db.DoorUnits.AsNoTracking().AnyAsync(u => u.Id == unitId && u.Active, cancellationToken))
        {
            return DoorUnitErrors.Inactive;
        }

        var live =await db.ServiceTickets.FirstOrDefaultAsync(t => t.DoorUnitId == unitId && (t.Status == ServiceTicketStatus.Open || t.Status == ServiceTicketStatus.Scheduled), cancellationToken);
        if (live is not null)
        {
            live.AppendNote(command.Description!, clock.Today);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new PublicServiceRequestResponse(live.No, true);
        }

        var opened = await opener.OpenAsync(TicketSource.Public, unit.OrderId, unit.OrderNo, unit.Id, command.Name, command.Phone, command.Description, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        var ticket = opened.Value;
        await notifier.NotifyAsync(
            new NotificationDraft(
                "aftersales-request",
                NotificationSeverity.Info,
                new LocalizedText("طلب صيانة جديد", "New service request"),
                new LocalizedText($"{ticket.No} — الباب {unit.Code}", $"{ticket.No} — door {unit.Code}"),
                $"/admin/aftersales?ticket={ticket.Id}",
                Permissions.AftersalesView,
                null,
                "service-tickets",
                ticket.Id,
                $"srv:{ticket.Id}"),
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new PublicServiceRequestResponse(ticket.No, false);
    }
}
