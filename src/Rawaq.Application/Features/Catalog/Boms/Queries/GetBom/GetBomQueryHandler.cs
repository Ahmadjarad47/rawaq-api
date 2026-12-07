using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Boms.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Boms.Queries.GetBom;

internal sealed class GetBomQueryHandler(IApplicationDbContext db, BomCosting costing) : IQueryHandler<GetBomQuery, BomResponse>
{
    public async ValueTask<Result<BomResponse>> Handle(GetBomQuery query, CancellationToken cancellationToken)
    {
        var bom = await db.Boms.AsNoTracking().Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == query.ProductId, cancellationToken);
        if (bom is null)
        {
            return BomErrors.NotFound;
        }

        var items = await costing.ItemsAsync([.. bom.Lines.Select(l => l.StockItemId)], cancellationToken);
        return costing.ToResponse(bom, items, await costing.ColorCountAsync(bom.ProductId, cancellationToken));
    }
}
