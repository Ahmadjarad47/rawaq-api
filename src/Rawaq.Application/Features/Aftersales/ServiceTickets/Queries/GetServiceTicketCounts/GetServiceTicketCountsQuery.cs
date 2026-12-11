using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTicketCounts;

/// <summary>The number of service tickets in each status, for the status buttons of the list (one grouped query).</summary>
public sealed record GetServiceTicketCountsQuery : IQuery<ServiceTicketCountsResponse>;
