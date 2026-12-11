using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.UpdateServiceTicket;

/// <summary>R7, R10: the contact, the description, the in-warranty flag, the amount of a paid visit and the staff note of a live ticket (If-Match). <c>ServiceTicket.ChargeInWarranty</c> (409), <c>ServiceTicket.NotEditable</c> (409) for a final ticket.</summary>
public sealed record UpdateServiceTicketCommand(
    Guid Id,
    string? ContactName,
    string? ContactPhone,
    string? Description,
    bool? InWarranty,
    decimal? ChargeAmount,
    string? StaffNote,
    uint ExpectedVersion) : ICommand<ServiceTicketResponse>, ITransactionalCommand;
