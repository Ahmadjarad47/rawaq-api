using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>
/// The media on the product responses (spec 28 section 5), one query per read whatever the number of products. With <c>publicOnly</c> a photo shows only when it has no colour or its
/// colour is one of the product's current colours (R14); without it (the dashboard) every live row shows. The product's names fill a blank alternative text.
/// </summary>
internal sealed class ProductMediaReader(IApplicationDbContext db)
{
    /// <summary>The summary of each product asked for (<see cref="MediaSummary.None"/> for one without media).</summary>
    public async Task<IReadOnlyDictionary<Guid, MediaSummary>> SummariesAsync(IReadOnlyCollection<Guid> productIds, bool publicOnly, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, MediaSummary>();
        }

        var rows = await LiveRows(db.ProductMedia.Where(m => productIds.Contains(m.ProductId)), publicOnly).ToListAsync(cancellationToken);
        var byProduct = rows.ToLookup(r => r.ProductId);
        return productIds.Distinct().ToDictionary(id => id, id => Summary([.. byProduct[id]]));
    }

    /// <summary>The cover, the photos (cover first, then by sort order) and the model of one product.</summary>
    public async Task<MediaDetail> DetailAsync(Guid productId, bool publicOnly, CancellationToken cancellationToken)
    {
        var rows = await LiveRows(db.ProductMedia.Where(m => m.ProductId == productId), publicOnly).ToListAsync(cancellationToken);
        var photos = rows.Where(r => r.Kind == MediaKind.Photo).OrderByDescending(r => r.IsCover).ThenBy(r => r.SortOrder).ThenBy(r => r.Id).Select(Photo).ToList();
        var model = rows.FirstOrDefault(r => r.Kind == MediaKind.Model);
        return new MediaDetail(
            CoverOf(rows),
            photos,
            model is null ? null : new PublicModel(ProductMediaUrls.Public(model.Id, model.Hash[..8], MediaVariant.Model), model.Size, model.TintMaterial));
    }

    private static MediaSummary Summary(IReadOnlyList<Row> rows) =>
        new(CoverOf(rows), rows.Any(r => r.Kind == MediaKind.Model), rows.Count(r => r.Kind == MediaKind.Photo));

    /// <summary>The live cover among <paramref name="rows"/> (already filtered by R14 in a public read), or null.</summary>
    private static PublicPhoto? CoverOf(IReadOnlyList<Row> rows) => rows.FirstOrDefault(r => r.IsCover) is { } cover ? Photo(cover) : null;

    private static PublicPhoto Photo(Row r)
    {
        var hash8 = r.Hash[..8];
        return new PublicPhoto(
            r.Id,
            r.Color,
            new LocalizedAlt(string.IsNullOrWhiteSpace(r.AltAr) ? r.Name : r.AltAr, string.IsNullOrWhiteSpace(r.AltEn) ? r.NameEn : r.AltEn),
            r.Width ?? 0,
            r.Height ?? 0,
            new PublicPhotoSrc(
                ProductMediaUrls.Public(r.Id, hash8, MediaVariant.W480),
                ProductMediaUrls.Public(r.Id, hash8, MediaVariant.W960),
                ProductMediaUrls.Public(r.Id, hash8, MediaVariant.W1600),
                ProductMediaUrls.Public(r.Id, hash8, MediaVariant.Jpg1600)));
    }

    /// <summary>The live rows of <paramref name="media"/> with their product's names; R14 when <paramref name="publicOnly"/>.</summary>
    private IQueryable<Row> LiveRows(IQueryable<ProductMedia> media, bool publicOnly)
    {
        var rows = from m in media.AsNoTracking()
                   where m.DeletedAt == null
                   join p in db.Products on m.ProductId equals p.Id
                   select new { m, p };
        if (publicOnly)
        {
            rows = rows.Where(x => x.m.Color == null || x.p.Colors.Any(c => c.Color == x.m.Color));
        }

        return rows.Select(x => new Row(
            x.m.Id, x.m.ProductId, x.m.Kind, x.m.Color, x.m.IsCover, x.m.SortOrder, x.m.AltAr, x.m.AltEn, x.m.TintMaterial, x.m.Hash, x.m.Size, x.m.Width, x.m.Height, x.p.Name, x.p.NameEn));
    }

    private sealed record Row(
        Guid Id,
        Guid ProductId,
        MediaKind Kind,
        string? Color,
        bool IsCover,
        short SortOrder,
        string? AltAr,
        string? AltEn,
        string? TintMaterial,
        string Hash,
        long Size,
        int? Width,
        int? Height,
        string Name,
        string NameEn);
}
