namespace Rawaq.Application.Abstractions.Files;

/// <summary>Helpers for the streams <see cref="IFileStore.OpenReadAsync"/> hands back.</summary>
public static class StoredStreams
{
    /// <summary>The size of the content: the store knows it (a file, or the Content-Length of an S3 object, whose stream cannot seek); -1 only for a stream that cannot tell.</summary>
    public static long KnownLength(this Stream content)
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
