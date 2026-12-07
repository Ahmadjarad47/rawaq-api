using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerStats;

internal sealed class GetCustomerStatsQueryHandler(IApplicationDbContext db, ICustomerOrderStats stats)
    : IQueryHandler<GetCustomerStatsQuery, CustomerStatsResponse>
{
    public async ValueTask<Result<CustomerStatsResponse>> Handle(GetCustomerStatsQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == query.Id, cancellationToken))
        {
            return CustomerErrors.NotFound;
        }

        var totals = await stats.Totals().Where(s => s.CustomerId == query.Id).FirstOrDefaultAsync(cancellationToken);
        return totals is null
            ? new CustomerStatsResponse(0, 0m, 0m, 0m)
            : new CustomerStatsResponse(totals.Orders, totals.Total, totals.Paid, totals.Total - totals.Paid);
    }
}
