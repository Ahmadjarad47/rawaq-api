using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.CreateServiceTicket;

/// <summary>
/// R14 (staff ticket): a service ticket for an order (not cancelled; at the Installed stage or with door units) and optionally one of its doors. The name and phone default to the customer's. Numbered <c>SRV-YYYY-NNNNN</c>;
/// <c>ServiceTicket.AlreadyOpen</c> (409) when the door already has a live ticket.
/// </summary>
public sealed record CreateServiceTicketCommand(Guid? OrderId, Guid? DoorUnitId, string? ContactName, string? ContactPhone, string? Description) : ICommand<ServiceTicketResponse>, ITransactionalCommand;
