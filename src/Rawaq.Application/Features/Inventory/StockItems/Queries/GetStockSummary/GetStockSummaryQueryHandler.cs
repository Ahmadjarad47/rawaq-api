using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockSummary;

internal sealed class GetStockSummaryQueryHandler(IApplicationDbContext db) : IQueryHandler<GetStockSummaryQuery, StockSummaryResponse>
{
    public async ValueTask<Result<StockSummaryResponse>> Handle(GetStockSummaryQuery query, CancellationToken cancellationToken)
    {
        var row = await db.StockItems.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Value = g.Sum(i => Math.Round(i.Qty * i.Cost, 3)),
                Low = g.Count(i => i.Active && i.Qty > 0 && i.Qty <= i.MinQty),
                Out = g.Count(i => i.Active && i.Qty <= 0),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? new StockSummaryResponse(0, 0m, 0, 0) : new StockSummaryResponse(row.Count, row.Value, row.Low, row.Out);
    }
}
