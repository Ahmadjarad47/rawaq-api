using FluentValidation;
using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ChangeServiceTicketStatus;

internal sealed class ChangeServiceTicketStatusCommandValidator : AbstractValidator<ChangeServiceTicketStatusCommand>
{
    public ChangeServiceTicketStatusCommandValidator() =>
        RuleFor(c => c.Status).NotNull().Must(s => s is ServiceTicketStatus.Open or ServiceTicketStatus.Done or ServiceTicketStatus.Closed or ServiceTicketStatus.Cancelled)
            .WithMessage("الحالة: open أو done أو closed أو cancelled (الجدولة من رابطها).");
}
