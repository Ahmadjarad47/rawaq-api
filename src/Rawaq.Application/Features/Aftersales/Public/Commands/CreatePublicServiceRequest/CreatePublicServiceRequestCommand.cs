using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Aftersales.Public.Commands.CreatePublicServiceRequest;

/// <summary>
/// R4, R7, R8, R19: a customer's service request from the public door page (anonymous). A refused shape is <c>ServiceTicket.Invalid</c> (400, <c>failedRules</c>); a cancelled order is <c>DoorUnit.OrderCancelled</c> (409);
/// a door that already has a live ticket gets the new description added to the ticket's staff note and the existing number back; otherwise a new ticket is opened and the staff holding <c>aftersales.view</c> are notified.
/// </summary>
public sealed record CreatePublicServiceRequestCommand(string Token, string? Name, string? Phone, string? Description) : ICommand<PublicServiceRequestResponse>, ITransactionalCommand;
