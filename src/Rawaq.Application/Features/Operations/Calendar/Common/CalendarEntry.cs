namespace Rawaq.Application.Features.Operations.Calendar.Common;

/// <summary>
/// R7: one job (<c>Type</c> <c>job</c>, <c>Kind</c> <c>delivery</c> or <c>installation</c>, the job status kebab-case) or one service visit (<c>visit</c>, <c>service</c>, the ticket status <c>scheduled</c> or
/// <c>done</c>) on the calendar. <c>Version</c> is the ETag of the job or of the ticket (to move it); <c>Doors</c> is the door count of the order of a job; a visit carries its ticket number, the door code
/// and whether it is under warranty.
/// </summary>
public sealed record CalendarEntry(
    string Type,
    Guid Id,
    Guid TeamId,
    DateOnly Date,
    string Window,
    string Kind,
    string Status,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    string Address,
    int? Doors,
    string? Notes,
    uint Version,
    string? TicketNo,
    string? DoorCode,
    bool? InWarranty);
