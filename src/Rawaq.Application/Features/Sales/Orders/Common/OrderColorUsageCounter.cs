using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>Source <c>orders</c> for a door colour (spec 02 R6): the order lines that use it (the pinned <c>color_kind</c>, <c>color</c> pair is indexed).</summary>
internal sealed class OrderColorUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "orders";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        if (target.Kind != LookupKinds.DoorColor)
        {
            return Task.FromResult(0);
        }

        var code = target.Code;
        return db.Set<OrderItem>().CountAsync(i => EF.Property<string>(i, "ColorKind") == LookupKinds.DoorColor && i.Color == code, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind == LookupKinds.DoorColor
            ? await db.Set<OrderItem>().AsNoTracking().Where(i => i.Color != null).GroupBy(i => i.Color!).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken)
            : new Dictionary<string, int>();
}
