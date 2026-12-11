using FluentValidation;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.CreateServiceTicket;

internal sealed class CreateServiceTicketCommandValidator : AbstractValidator<CreateServiceTicketCommand>
{
    public CreateServiceTicketCommandValidator() =>
        RuleFor(c => c.OrderId).NotNull().NotEqual(Guid.Empty).WithMessage("الطلب مطلوب.");
}
