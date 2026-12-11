using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ScheduleServiceTicket;

internal sealed class ScheduleServiceTicketCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IActivityLog activity, IClock clock)
    : ICommandHandler<ScheduleServiceTicketCommand, ServiceTicketResponse>
{
    public async ValueTask<Result<ServiceTicketResponse>> Handle(ScheduleServiceTicketCommand command, CancellationToken cancellationToken)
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

        if (!ServiceTicketRules.CanTransition(ticket.Status, ServiceTicketStatus.Scheduled))
        {
            return ServiceTicketErrors.InvalidTransition;
        }

        // R12: the team must exist (a plain 400) and be active (409).
        var teamId = command.TeamId!.Value;
        var team = await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => new { t.Active }).FirstOrDefaultAsync(cancellationToken);
        if (team is null)
        {
            return ServiceTicketErrors.ScheduleInvalid(["teamId"]);
        }

        if (!team.Active)
        {
            return ServiceTicketErrors.TeamInactive;
        }

        var workingDays = await db.AppSettings.AsNoTracking().Select(s => s.WorkingDays).FirstAsync(cancellationToken);
        var calendar = new WorkCalendar(workingDays.Select(d => (int)d));
        var date = command.VisitDate!.Value;
        if (ticket.Schedule(date, command.VisitWindow!.Value, teamId, clock.Today, calendar) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        activity.Write(ActivityKind.Service, ActivityTexts.ServiceTicketScheduled(ticket.No, date), new ActivitySubject("service-tickets", ticket.Id, ticket.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ServiceTicketReader.LoadAsync(db, ticket.Id, cancellationToken) ?? throw new InvalidOperationException("The service ticket that was just saved is missing.");
    }
}
