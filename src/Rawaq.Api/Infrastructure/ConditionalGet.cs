using Microsoft.Net.Http.Headers;

namespace Rawaq.Api.Infrastructure;

/// <summary>The conditional GET of the cached responses (public JSON, attachments, product media): whether the client already holds the current version.</summary>
public static class ConditionalGet
{
    /// <summary>True when the request's <c>If-None-Match</c> lists <paramref name="etag"/> (quoted, as sent in the <c>ETag</c> header) or <c>*</c>: the answer is then <c>304</c>.</summary>
    public static bool IfNoneMatchHits(this HttpRequest request, string etag) =>
        request.Headers.IfNoneMatch.ToString() is { Length: > 0 } header
        && EntityTagHeaderValue.TryParseList(header.Split(','), out var tags)
        && tags.Any(t => t.Tag == etag || t.Tag == "*");
}
