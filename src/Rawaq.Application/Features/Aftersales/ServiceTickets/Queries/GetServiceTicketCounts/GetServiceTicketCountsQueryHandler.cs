using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTicketCounts;

internal sealed class GetServiceTicketCountsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetServiceTicketCountsQuery, ServiceTicketCountsResponse>
{
    public async ValueTask<Result<ServiceTicketCountsResponse>> Handle(GetServiceTicketCountsQuery query, CancellationToken cancellationToken)
    {
        var rows = await db.ServiceTickets.AsNoTracking().GroupBy(t => t.Status).Select(g => new { Status = g.Key, N = g.Count() }).ToListAsync(cancellationToken);
        int Of(ServiceTicketStatus status) => rows.FirstOrDefault(r => r.Status == status)?.N ?? 0;
        return new ServiceTicketCountsResponse(
            Of(ServiceTicketStatus.Open), Of(ServiceTicketStatus.Scheduled), Of(ServiceTicketStatus.Done), Of(ServiceTicketStatus.Closed), Of(ServiceTicketStatus.Cancelled), rows.Sum(r => r.N));
    }
}
