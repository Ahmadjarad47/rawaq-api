using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>The dashboard's view of a product's media rows (spec 28 section 5): the uploader's name and the colour flag of R14 on each one.</summary>
internal static class ProductMediaListing
{
    /// <summary>The live rows of one product (tracked or not), the cover first and then by sort order; <paramref name="productColors"/> are its current colour codes.</summary>
    public static async Task<MediaListResponse> ToListResponseAsync(
        this IApplicationDbContext db, IEnumerable<ProductMedia> live, IReadOnlyCollection<string> productColors, CancellationToken cancellationToken)
    {
        var ordered = live.OrderByDescending(m => m.IsCover).ThenBy(m => m.SortOrder).ThenBy(m => m.Id).ToList();
        var uploaders = ordered.Select(m => m.CreatedBy).OfType<Guid>().Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => uploaders.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        return new MediaListResponse([.. ordered.Select(m => m.ToResponse(productColors, m.CreatedBy is { } by ? names.GetValueOrDefault(by) : null))]);
    }

    /// <summary>One row as <see cref="MediaResponse"/>.</summary>
    public static async Task<MediaResponse> ToResponseAsync(
        this IApplicationDbContext db, ProductMedia media, IReadOnlyCollection<string> productColors, CancellationToken cancellationToken)
    {
        var uploadedBy = await db.Users.AsNoTracking().Where(u => u.Id == media.CreatedBy).Select(u => u.Name).FirstOrDefaultAsync(cancellationToken);
        return media.ToResponse(productColors, uploadedBy);
    }
}
