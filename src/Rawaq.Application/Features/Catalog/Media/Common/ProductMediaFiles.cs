using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;
using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>Opens one stored file of a live media row for the three ways the files are served (spec 28 R12, R12b, R13).</summary>
internal static class ProductMediaFiles
{
    /// <summary>
    /// The variant of a row of <paramref name="kind"/>, or null when the variant does not belong to that kind (<c>model.glb</c> of a photo, <c>960.webp</c> of a model) or the store has no
    /// such file. The ETag is the first 32 hex characters of the row's hash and the variant's file name (the variants of a row share the hash).
    /// </summary>
    public static async Task<MediaContent?> OpenAsync(
        this IFileStore store, Guid productId, Guid mediaId, MediaKind kind, string hash, MediaVariant variant, CancellationToken cancellationToken)
    {
        if (!MediaVariants.For(kind).Contains(variant))
        {
            return null;
        }

        var content = await store.OpenReadAsync(ProductMediaKeys.For(productId, mediaId, variant), cancellationToken);
        return content is null ? null : new MediaContent(content, variant, KnownLength(content), $"{hash[..32]}-{MediaVariants.FileName(variant)}");
    }

    /// <summary>The store knows the size (a file, or the Content-Length of an S3 object, whose stream cannot seek); -1 only for a stream that cannot tell.</summary>
    private static long KnownLength(Stream content)
    {
        try
        {
            return content.Length;
        }
        catch (NotSupportedException)
        {
            return -1;
        }
    }
}
