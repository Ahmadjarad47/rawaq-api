using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItemById;

internal sealed class GetStockItemByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetStockItemByIdQuery, StockItemResponse>
{
    public async ValueTask<Result<StockItemResponse>> Handle(GetStockItemByIdQuery query, CancellationToken cancellationToken)
    {
        var item = await db.StockItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == query.Id, cancellationToken);
        return item is null ? StockItemErrors.NotFound : StockItemResponse.From(item);
    }
}
