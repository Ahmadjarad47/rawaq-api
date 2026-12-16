using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Events.Tickets.Commands.RedeemTicket;

/// <summary>
/// The ticket is single use and lives 60 seconds, but the session it was issued under may have ended in between (revoked, password
/// changed, account suspended): a stream is opened only while that session is still active and the account can still sign in.
/// </summary>
internal sealed class RedeemTicketCommandHandler(IEventTicketService tickets, IApplicationDbContext db, IAccessService access, IClock clock)
    : ICommandHandler<RedeemTicketCommand, TicketInfo>
{
    public async ValueTask<Result<TicketInfo>> Handle(RedeemTicketCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Ticket))
        {
            return SseErrors.TicketInvalid;
        }

        var info = await tickets.RedeemAsync(command.Ticket, command.Scope, cancellationToken);
        if (info?.SessionId is not { } sessionId)
        {
            return SseErrors.TicketInvalid;
        }

        var now = clock.UtcNow;
        var sessionActive = await db.Sessions.AsNoTracking()
            .AnyAsync(s => s.Id == sessionId && s.UserId == info.UserId && s.RevokedAt == null && s.ExpiresAt > now, cancellationToken);
        if (!sessionActive || (await access.GetAsync(info.UserId, cancellationToken))?.CanSignIn != true)
        {
            return SseErrors.TicketInvalid;
        }

        return info;
    }
}
