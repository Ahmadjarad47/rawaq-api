using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Events.Tickets.Commands.IssueTicket;

internal sealed class IssueTicketCommandHandler(IUserContext user, IEventTicketService tickets)
    : ICommandHandler<IssueTicketCommand, TicketResponse>
{
    public async ValueTask<Result<TicketResponse>> Handle(IssueTicketCommand command, CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId)
        {
            return Error.Unauthorized("Auth.Unauthorized", "يجب تسجيل الدخول.");
        }

        var ticket = await tickets.IssueAsync(userId, user.SessionId, command.Scope ?? TicketScopes.Events, cancellationToken);
        return new TicketResponse(ticket, 60);
    }
}
