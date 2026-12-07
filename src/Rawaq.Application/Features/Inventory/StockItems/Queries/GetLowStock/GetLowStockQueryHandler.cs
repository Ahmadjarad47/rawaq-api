using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetLowStock;

internal sealed class GetLowStockQueryHandler(IApplicationDbContext db) : IQueryHandler<GetLowStockQuery, IReadOnlyList<StockItemResponse>>
{
    public async ValueTask<Result<IReadOnlyList<StockItemResponse>>> Handle(GetLowStockQuery query, CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(query.Limit ?? GetLowStockQuery.DefaultLimit, 1, GetLowStockQuery.MaxLimit);
        var items = await db.StockItems.AsNoTracking()
            .Where(i => i.Active && i.Qty <= i.MinQty)
            .OrderBy(i => i.MinQty > 0 ? i.Qty / i.MinQty : 0m)
            .ThenBy(i => i.Name)
            .ThenBy(i => i.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<StockItemResponse>>([.. items.Select(StockItemResponse.From)]);
    }
}
