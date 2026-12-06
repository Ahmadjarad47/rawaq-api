using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Events.Tickets.Commands.IssueTicket;

/// <summary>Issues a single-use SSE ticket. Scope is <c>events</c> (default) or <c>analytics</c>.</summary>
public sealed record IssueTicketCommand(string? Scope) : ICommand<TicketResponse>;
