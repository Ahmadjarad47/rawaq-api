using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>
/// The real <see cref="IStockItemReader"/> over <c>inventory.stock_items</c> (spec 07 section 1.1): it replaces the placeholder of part 03, so the BOM checks its materials (R13)
/// and costs them. One indexed read of the ids asked for.
/// </summary>
internal sealed class StockItemReader(IApplicationDbContext db) : IStockItemReader
{
    public bool IsAvailable => true;

    public async Task<IReadOnlyList<StockItemInfo>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var wanted = ids.Distinct().ToList();
        return await db.StockItems.AsNoTracking()
            .Where(i => wanted.Contains(i.Id))
            .Select(i => new StockItemInfo(i.Id, i.Name, i.Unit, i.Cost, i.Active))
            .ToListAsync(cancellationToken);
    }
}
