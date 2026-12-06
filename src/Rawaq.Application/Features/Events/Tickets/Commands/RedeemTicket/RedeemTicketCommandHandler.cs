using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Events.Tickets.Commands.RedeemTicket;

internal sealed class RedeemTicketCommandHandler(IEventTicketService tickets) : ICommandHandler<RedeemTicketCommand, TicketInfo>
{
    public async ValueTask<Result<TicketInfo>> Handle(RedeemTicketCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Ticket))
        {
            return SseErrors.TicketInvalid;
        }

        var info = await tickets.RedeemAsync(command.Ticket, command.Scope, cancellationToken);
        if (info is null)
        {
            return SseErrors.TicketInvalid;
        }

        return info;
    }
}
