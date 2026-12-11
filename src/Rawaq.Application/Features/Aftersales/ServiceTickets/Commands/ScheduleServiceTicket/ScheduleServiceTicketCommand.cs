using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ScheduleServiceTicket;

/// <summary>R11, R12: schedules (or reschedules) a live ticket on a date (today or later, a working day), half of the day and an active team (If-Match). <c>ServiceTicket.ScheduleInvalid</c> (400), <c>Team.Inactive</c> (409).</summary>
public sealed record ScheduleServiceTicketCommand(Guid Id, DateOnly? VisitDate, JobWindow? VisitWindow, Guid? TeamId, uint ExpectedVersion) : ICommand<ServiceTicketResponse>, ITransactionalCommand;
