using FluentValidation;
using Rawaq.Application.Abstractions.Events;

namespace Rawaq.Application.Features.Events.Tickets.Commands.IssueTicket;

internal sealed class IssueTicketCommandValidator : AbstractValidator<IssueTicketCommand>
{
    public IssueTicketCommandValidator() =>
        RuleFor(c => c.Scope)
            .Must(scope => scope is null || TicketScopes.IsValid(scope))
            .WithMessage("نطاق التذكرة يجب أن يكون events أو analytics.");
}
