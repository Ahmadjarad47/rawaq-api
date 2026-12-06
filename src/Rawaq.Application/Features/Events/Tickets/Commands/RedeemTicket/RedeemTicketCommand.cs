using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Events.Tickets.Commands.RedeemTicket;

/// <summary>Consumes a ticket for a stream of the given scope; any failure is <c>Sse.TicketInvalid</c> (401).</summary>
public sealed record RedeemTicketCommand(string? Ticket, string Scope) : ICommand<TicketInfo>;
