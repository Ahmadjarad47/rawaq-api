using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTickets;

/// <summary>A page of service tickets (spec 19 section 5): by status, team, visit dates, in-warranty flag and a free text; the newest first.</summary>
public sealed record GetServiceTicketsQuery(ServiceTicketFilter Filter, int Page, int PageSize) : IQuery<PagedList<ServiceTicketListItem>>;
