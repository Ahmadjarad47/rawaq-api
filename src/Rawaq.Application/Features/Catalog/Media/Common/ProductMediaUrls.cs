using System.Globalization;
using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>The relative URLs the site reads the files by (spec 28 section 5, R12 and R12b).</summary>
public static class ProductMediaUrls
{
    /// <summary>
    /// The public URL of one file of a row: <c>/api/v1/public/media/{id}/{hash8}/{variant}</c>. It changes with the content (<paramref name="hash8"/>), so it is cached for a year
    /// (R12).
    /// </summary>
    public static string Public(Guid id, string hash8, MediaVariant variant) =>
        string.Create(CultureInfo.InvariantCulture, $"/api/v1/public/media/{id}/{hash8}/{MediaVariants.FileName(variant)}");

    /// <summary>The stable share image of a product (the JPEG of its current cover, R12b): <c>/api/v1/public/products/{slug}/cover.jpg</c>.</summary>
    public static string Cover(string slug) => $"/api/v1/public/products/{slug}/cover.jpg";
}
