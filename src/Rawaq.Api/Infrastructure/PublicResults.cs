using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Net.Http.Headers;
using Rawaq.Domain.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// Public (anonymous) GET responses: an ETag made from the content hash (<c>"h-..."</c>), <c>304</c> on a matching
/// <c>If-None-Match</c>, and <c>Cache-Control: public, max-age=60, stale-while-revalidate=600</c>.
/// </summary>
public static class PublicResults
{
    public const string CacheControl = "public, max-age=60, stale-while-revalidate=600";

    /// <summary>Report responses (part 09): the same content-hash ETag and 304, but private and always revalidated.</summary>
    public const string PrivateCacheControl = "private, no-cache";

    public static IResult ToPublicCachedResult<T>(this Result<T> result, HttpContext http) => result.ToHashedResult(http, CacheControl);

    /// <summary>The body with an ETag from its hash, 304 when If-None-Match matches, and the given Cache-Control.</summary>
    public static IResult ToHashedResult<T>(this Result<T> result, HttpContext http, string cacheControl)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        var options = http.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(result.Value, options.SerializerOptions);
        var etag = $"\"h-{Convert.ToHexStringLower(SHA256.HashData(bytes))[..24]}\"";

        http.Response.Headers.ETag = etag;
        http.Response.Headers.CacheControl = cacheControl;

        if (http.Request.Headers.IfNoneMatch.ToString() is { Length: > 0 } header
            && EntityTagHeaderValue.TryParseList(header.Split(','), out var tags)
            && tags.Any(t => t.Tag == etag || t.Tag == "*"))
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        return Results.Bytes(bytes, "application/json");
    }
}
