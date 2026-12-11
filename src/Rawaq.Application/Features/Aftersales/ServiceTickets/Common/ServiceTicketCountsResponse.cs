namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>The number of tickets in each status (the buttons of the list) and the total.</summary>
public sealed record ServiceTicketCountsResponse(int Open, int Scheduled, int Done, int Closed, int Cancelled, int All);
