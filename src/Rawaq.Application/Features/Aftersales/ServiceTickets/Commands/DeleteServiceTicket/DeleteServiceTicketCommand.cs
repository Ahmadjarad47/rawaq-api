using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.DeleteServiceTicket;

/// <summary>R15: deletes a ticket that is open, or cancelled with no visit (If-Match). <c>ServiceTicket.NotDeletable</c> (409) otherwise.</summary>
public sealed record DeleteServiceTicketCommand(Guid Id, uint ExpectedVersion) : ICommand;
