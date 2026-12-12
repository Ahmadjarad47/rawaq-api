namespace Rawaq.Domain.Aftersales;

/// <summary>The status of a service ticket (spec 19 R11). The API and the database write it kebab-case. <c>Done</c>, <c>Closed</c> and <c>Cancelled</c> are final.</summary>
public enum ServiceTicketStatus
{
    Open,
    Scheduled,
    Done,
    Closed,
    Cancelled,
}
