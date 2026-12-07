using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderSummary;

internal sealed class GetPurchaseOrderSummaryQueryHandler(IApplicationDbContext db) : IQueryHandler<GetPurchaseOrderSummaryQuery, PoSummaryResponse>
{
    public async ValueTask<Result<PoSummaryResponse>> Handle(GetPurchaseOrderSummaryQuery query, CancellationToken cancellationToken)
    {
        var groups = await db.PurchaseOrders.AsNoTracking()
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, N = g.Count(), Value = g.Sum(p => p.Total) })
            .ToListAsync(cancellationToken);

        var byStatus = Enum.GetValues<PurchaseOrderStatus>().ToDictionary(
            s => JsonNamingPolicy.KebabCaseLower.ConvertName(s.ToString()),
            s => groups.FirstOrDefault(g => g.Status == s)?.N ?? 0);
        var open = groups.Where(g => PurchaseOrder.IsOpen(g.Status)).ToList();
        return new PoSummaryResponse(open.Sum(g => g.N), open.Sum(g => g.Value), byStatus);
    }
}
