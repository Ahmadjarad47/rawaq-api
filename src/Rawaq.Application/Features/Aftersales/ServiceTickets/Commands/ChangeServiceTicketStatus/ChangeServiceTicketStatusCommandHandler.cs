using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ChangeServiceTicketStatus;

internal sealed class ChangeServiceTicketStatusCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IActivityLog activity, IClock clock)
    : ICommandHandler<ChangeServiceTicketStatusCommand, ServiceTicketResponse>
{
    public async ValueTask<Result<ServiceTicketResponse>> Handle(ChangeServiceTicketStatusCommand command, CancellationToken cancellationToken)
    {
        var ticket = await db.ServiceTickets.FirstOrDefaultAsync(t => t.Id == command.Id, cancellationToken);
        if (ticket is null)
        {
            return ServiceTicketErrors.NotFound;
        }

        if (!ticket.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var target = command.Status!.Value;
        if (ticket.ChangeStatus(target, command.ResolutionNote, command.ChargeAmount, clock.UtcNow) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        var subject = new ActivitySubject("service-tickets", ticket.Id, ticket.No);
        if (target == ServiceTicketStatus.Done)
        {
            activity.Write(ActivityKind.Service, ActivityTexts.ServiceTicketDone(ticket.No), subject);
        }
        else if (target == ServiceTicketStatus.Closed)
        {
            activity.Write(ActivityKind.Service, ActivityTexts.ServiceTicketClosed(ticket.No), subject);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ServiceTicketReader.LoadAsync(db, ticket.Id, cancellationToken) ?? throw new InvalidOperationException("The service ticket that was just saved is missing.");
    }
}
