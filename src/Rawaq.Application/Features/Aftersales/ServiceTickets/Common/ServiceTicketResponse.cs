using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>One service ticket with its order, customer, door and team names. <c>Version</c> is the ETag.</summary>
public sealed record ServiceTicketResponse(
    Guid Id,
    string No,
    ServiceTicketStatus Status,
    TicketSource Source,
    Guid OrderId,
    string OrderNo,
    Guid CustomerId,
    string CustomerName,
    Guid? DoorUnitId,
    string? DoorCode,
    string ContactName,
    string ContactPhone,
    string Description,
    DateOnly? VisitDate,
    JobWindow? VisitWindow,
    Guid? TeamId,
    string? TeamName,
    bool InWarranty,
    decimal? ChargeAmount,
    string? ResolutionNote,
    string? StaffNote,
    DateTimeOffset? DoneAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset CreatedAt,
    uint Version);
