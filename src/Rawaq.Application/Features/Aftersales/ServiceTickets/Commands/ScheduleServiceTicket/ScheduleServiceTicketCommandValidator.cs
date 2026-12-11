using FluentValidation;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ScheduleServiceTicket;

internal sealed class ScheduleServiceTicketCommandValidator : AbstractValidator<ScheduleServiceTicketCommand>
{
    public ScheduleServiceTicketCommandValidator()
    {
        RuleFor(c => c.VisitDate).NotNull().WithMessage("تاريخ الزيارة مطلوب.");
        RuleFor(c => c.VisitWindow).NotNull().WithMessage("الفترة مطلوبة: am أو pm.");
        RuleFor(c => c.TeamId).NotNull().NotEqual(Guid.Empty).WithMessage("الفريق مطلوب.");
    }
}
