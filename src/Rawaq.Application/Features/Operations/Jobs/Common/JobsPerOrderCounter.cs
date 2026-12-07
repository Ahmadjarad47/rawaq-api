using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Jobs.Common;

/// <summary>Source <c>jobs</c> for an order delete (spec 06 R15): the jobs of the order, whatever their status (index <c>ix_jobs_order_kind_status</c>).</summary>
internal sealed class JobsPerOrderCounter(IApplicationDbContext db) : IUsageCounter<Order>
{
    public string Source => "jobs";

    public Task<int> CountAsync(Order target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Jobs.CountAsync(j => j.OrderId == id, cancellationToken);
    }
}
