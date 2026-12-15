namespace Rawaq.Api.Infrastructure;

/// <summary>Streams a stored file back (attachments, product media).</summary>
public static class StreamResults
{
    /// <summary>
    /// The content as it arrives, with <c>Content-Length</c> when <paramref name="length"/> is known (not -1). Results.Stream sets Content-Length only for a seekable stream; an S3 object
    /// is streamed as it arrives but its size is known.
    /// </summary>
    public static IResult WithKnownLength(HttpResponse response, Stream content, long length, string contentType)
    {
        if (length >= 0)
        {
            response.ContentLength = length;
        }

        return Results.Stream(content, contentType);
    }
}
