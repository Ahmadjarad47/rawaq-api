using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ChangeServiceTicketStatus;

/// <summary>
/// R11, R13, R10: moves a ticket to <c>open</c> (the visit is called off), <c>done</c>, <c>closed</c> or <c>cancelled</c> (If-Match). Done and closed need a resolution note (3 to 500); the amount of a paid visit may come with them.
/// <c>ServiceTicket.InvalidTransition</c> (409), <c>ServiceTicket.ResolutionRequired</c> (400), <c>ServiceTicket.ChargeInWarranty</c> (409).
/// </summary>
public sealed record ChangeServiceTicketStatusCommand(Guid Id, ServiceTicketStatus? Status, string? ResolutionNote, decimal? ChargeAmount, uint ExpectedVersion) : ICommand<ServiceTicketResponse>, ITransactionalCommand;
