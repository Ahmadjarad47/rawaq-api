using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Catalog.Products.Common;

/// <summary>Source <c>products</c>: the products that use a door type or family, and the product colours that use a door colour.</summary>
internal sealed class ProductUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "products";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        var code = target.Code;
        return target.Kind switch
        {
            LookupKinds.DoorType => db.Products.CountAsync(
                p => EF.Property<string>(p, "TypeKind") == LookupKinds.DoorType && p.Type == code, cancellationToken),
            LookupKinds.DoorFamily => db.Products.CountAsync(
                p => EF.Property<string>(p, "FamilyKind") == LookupKinds.DoorFamily && p.Family == code, cancellationToken),
            LookupKinds.DoorColor => db.Set<ProductColor>().CountAsync(
                c => EF.Property<string>(c, "ColorKind") == LookupKinds.DoorColor && c.Color == code, cancellationToken),
            _ => Task.FromResult(0),
        };
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind switch
        {
            LookupKinds.DoorType => await db.Products.AsNoTracking().GroupBy(p => p.Type).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken),
            LookupKinds.DoorFamily => await db.Products.AsNoTracking().GroupBy(p => p.Family).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken),
            LookupKinds.DoorColor => await db.Set<ProductColor>().AsNoTracking().GroupBy(c => c.Color).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken),
            _ => new Dictionary<string, int>(),
        };
}
