namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>
/// One line of the technician agenda (spec 17 section 5): a job (<c>Type = job</c>, the status of spec 08) or a service visit (<c>visit</c>, <c>scheduled</c> or <c>done</c>, kind <c>service</c>).
/// <c>Notes</c> is the job notes or the visit description; <c>Version</c> is the ETag of the job or ticket itself.
/// </summary>
public sealed record AgendaItem(
    string Type,
    Guid Id,
    string Kind,
    string Status,
    DateOnly Date,
    string Window,
    Guid TeamId,
    string TeamName,
    string? TeamNameEn,
    Guid OrderId,
    string OrderNo,
    string? TicketNo,
    string? DoorCode,
    string CustomerName,
    string? Phone,
    string Address,
    int? Doors,
    string? Notes,
    uint Version);
