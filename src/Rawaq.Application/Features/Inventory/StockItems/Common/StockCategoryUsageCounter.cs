using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>Source <c>stock-items</c> for a stock category (spec 02 R6): the stock items that use it (the pinned <c>category_kind</c>, <c>category</c> pair is indexed).</summary>
internal sealed class StockCategoryUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "stock-items";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        if (target.Kind != LookupKinds.StockCategory)
        {
            return Task.FromResult(0);
        }

        var code = target.Code;
        return db.StockItems.CountAsync(i => EF.Property<string>(i, "CategoryKind") == LookupKinds.StockCategory && i.Category == code, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind == LookupKinds.StockCategory
            ? await db.StockItems.AsNoTracking().GroupBy(i => i.Category).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken)
            : new Dictionary<string, int>();
}
