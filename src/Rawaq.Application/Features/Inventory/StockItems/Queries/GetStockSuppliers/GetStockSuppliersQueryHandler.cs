using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockSuppliers;

internal sealed class GetStockSuppliersQueryHandler(IApplicationDbContext db) : IQueryHandler<GetStockSuppliersQuery, IReadOnlyList<string>>
{
    public async ValueTask<Result<IReadOnlyList<string>>> Handle(GetStockSuppliersQuery query, CancellationToken cancellationToken)
    {
        var suppliers = await db.StockItems.AsNoTracking()
            .Where(i => i.Supplier != null)
            .Select(i => i.Supplier!)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<string>>(suppliers);
    }
}
