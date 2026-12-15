using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;

/// <summary>
/// One file of a media row to stream back (spec 28 R12, R12b, R13): the open content, the variant (the <c>Content-Type</c> comes from it, never from the store), the size (-1 when the store
/// cannot tell) and the strong ETag.
/// </summary>
public sealed record MediaContent(Stream Content, MediaVariant Variant, long Length, string ETag)
{
    public string ContentType => MediaVariants.ContentType(Variant);
}
