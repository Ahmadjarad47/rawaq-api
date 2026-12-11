namespace Rawaq.Domain.Aftersales;

/// <summary>The status graph of a service ticket (spec 19 R11).</summary>
public static class ServiceTicketRules
{
    /// <summary>
    /// <c>open to scheduled</c>, <c>scheduled to scheduled</c> (a new date), <c>scheduled to open</c> (the visit is called off), and <c>open</c> or <c>scheduled</c> to <c>done</c>, <c>closed</c> or
    /// <c>cancelled</c>. The final statuses go nowhere.
    /// </summary>
    public static bool CanTransition(ServiceTicketStatus from, ServiceTicketStatus to) => (from, to) switch
    {
        (ServiceTicketStatus.Open, ServiceTicketStatus.Scheduled) => true,
        (ServiceTicketStatus.Scheduled, ServiceTicketStatus.Scheduled) => true,
        (ServiceTicketStatus.Scheduled, ServiceTicketStatus.Open) => true,
        (ServiceTicketStatus.Open or ServiceTicketStatus.Scheduled, ServiceTicketStatus.Done or ServiceTicketStatus.Closed or ServiceTicketStatus.Cancelled) => true,
        _ => false,
    };

    /// <summary>Open or scheduled: the ticket is still being worked on (one such ticket per door).</summary>
    public static bool IsLive(ServiceTicketStatus status) => status is ServiceTicketStatus.Open or ServiceTicketStatus.Scheduled;

    public static bool IsFinal(ServiceTicketStatus status) => !IsLive(status);
}
