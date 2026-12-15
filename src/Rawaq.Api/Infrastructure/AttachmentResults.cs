using Microsoft.Net.Http.Headers;
using Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentContent;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// The bytes of an attachment (spec 15 R10): a strong ETag from the SHA-256, <c>304</c> on a matching <c>If-None-Match</c>, <c>Cache-Control: private, max-age=3600</c> (only the user's own browser
/// keeps it), <c>Content-Disposition</c> inline (or attachment when asked), and for an image a sandboxing Content-Security-Policy. The global nosniff header applies too.
/// </summary>
public static class AttachmentResults
{
    public const string CacheControl = "private, max-age=3600";

    public static IResult ToAttachmentResult(this Result<AttachmentContent> result, HttpContext http, bool download)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        var file = result.Value;
        var etag = $"\"{file.ETag}\"";
        var headers = http.Response.Headers;
        headers.ETag = etag;
        headers.CacheControl = CacheControl;
        if (file.ContentType != AttachmentLimits.Pdf)
        {
            headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        }

        if (http.Request.Headers.IfNoneMatch.ToString() is { Length: > 0 } header
            && EntityTagHeaderValue.TryParseList(header.Split(','), out var tags)
            && tags.Any(t => t.Tag == etag || t.Tag == "*"))
        {
            file.Content.Dispose();
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        var disposition = download ? "attachment" : "inline";
        headers.ContentDisposition = $"{disposition}; filename=\"{Ascii(file.FileName)}\"; filename*=UTF-8''{Uri.EscapeDataString(file.FileName)}";

        // Results.Stream sets Content-Length only for a seekable stream; an S3 object is streamed as it arrives but its size is known.
        if (file.Length >= 0)
        {
            http.Response.ContentLength = file.Length;
        }

        return Results.Stream(file.Content, file.ContentType);
    }

    /// <summary>The plain-ASCII fallback of a file name (the UTF-8 one is in <c>filename*</c>).</summary>
    private static string Ascii(string name) => new([.. name.Select(c => c is >= ' ' and < (char)127 and not '"' and not '\\' ? c : '_')]);
}
