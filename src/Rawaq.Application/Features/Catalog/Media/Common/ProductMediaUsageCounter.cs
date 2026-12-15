using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>Source <c>product-media</c> (spec 28 R15): the live product photos that use a door colour (the pinned <c>color_kind</c>, <c>color</c> pair is indexed).</summary>
internal sealed class ProductMediaUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "product-media";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        if (target.Kind != LookupKinds.DoorColor)
        {
            return Task.FromResult(0);
        }

        var code = target.Code;
        return LivePhotos().CountAsync(m => EF.Property<string>(m, "ColorKind") == LookupKinds.DoorColor && m.Color == code, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind == LookupKinds.DoorColor
            ? await LivePhotos().AsNoTracking().Where(m => m.Color != null).GroupBy(m => m.Color!).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken)
            : new Dictionary<string, int>();

    private IQueryable<ProductMedia> LivePhotos() => db.ProductMedia.Where(m => m.Kind == MediaKind.Photo && m.DeletedAt == null);
}
