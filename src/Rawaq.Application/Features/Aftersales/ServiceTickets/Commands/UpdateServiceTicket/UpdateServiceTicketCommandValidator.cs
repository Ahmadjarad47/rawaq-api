using FluentValidation;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.UpdateServiceTicket;

internal sealed class UpdateServiceTicketCommandValidator : AbstractValidator<UpdateServiceTicketCommand>
{
    public UpdateServiceTicketCommandValidator() =>
        RuleFor(c => c.InWarranty).NotNull().WithMessage("حالة الضمان مطلوبة (inWarranty).");
}
