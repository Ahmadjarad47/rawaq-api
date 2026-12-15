using Microsoft.Net.Http.Headers;
using Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// The files of the product media (spec 28 R12, R12b, R13): the <c>Content-Type</c> of the variant, a strong ETag and <c>304</c> on a matching <c>If-None-Match</c>, the given
/// <c>Cache-Control</c>, and the same security headers on every route (<c>nosniff</c>, a sandboxing Content-Security-Policy, same-origin resource policy). The model is
/// <c>inline; filename="model.glb"</c>.
/// </summary>
public static class MediaResults
{
    /// <summary>R12: the URL changes with the content, so it never needs revalidating.</summary>
    public const string PublicCacheControl = "public, max-age=31536000, immutable";

    /// <summary>R12b: the share cover keeps its URL when the cover changes.</summary>
    public const string CoverCacheControl = "public, max-age=3600";

    /// <summary>R13: only the user's own browser keeps it.</summary>
    public const string AdminCacheControl = "private, max-age=3600";

    public static IResult ToPublicMediaResult(this Result<MediaContent> result, HttpContext http) => result.ToMediaResult(http, PublicCacheControl);

    public static IResult ToCoverResult(this Result<MediaContent> result, HttpContext http) => result.ToMediaResult(http, CoverCacheControl);

    public static IResult ToAdminMediaResult(this Result<MediaContent> result, HttpContext http) => result.ToMediaResult(http, AdminCacheControl);

    private static IResult ToMediaResult(this Result<MediaContent> result, HttpContext http, string cacheControl)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        var file = result.Value;
        var etag = $"\"{file.ETag}\"";
        var headers = http.Response.Headers;
        headers.ETag = etag;
        headers.CacheControl = cacheControl;
        headers.XContentTypeOptions = "nosniff";
        headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        if (http.Request.Headers.IfNoneMatch.ToString() is { Length: > 0 } header
            && EntityTagHeaderValue.TryParseList(header.Split(','), out var tags)
            && tags.Any(t => t.Tag == etag || t.Tag == "*"))
        {
            file.Content.Dispose();
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        if (file.Variant == MediaVariant.Model)
        {
            headers.ContentDisposition = $"inline; filename=\"{MediaVariants.FileName(MediaVariant.Model)}\"";
        }

        // Results.Stream sets Content-Length only for a seekable stream; an S3 object is streamed as it arrives but its size is known.
        if (file.Length >= 0)
        {
            http.Response.ContentLength = file.Length;
        }

        return Results.Stream(file.Content, file.ContentType);
    }
}
