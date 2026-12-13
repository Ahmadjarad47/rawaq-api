using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>A row of the service ticket list.</summary>
public sealed record ServiceTicketListItem(
    Guid Id,
    string No,
    ServiceTicketStatus Status,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    string? DoorCode,
    string ContactName,
    string ContactPhone,
    DateOnly? VisitDate,
    JobWindow? VisitWindow,
    string? TeamName,
    bool InWarranty,
    DateTimeOffset CreatedAt);
