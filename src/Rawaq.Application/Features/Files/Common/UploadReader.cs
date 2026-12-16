namespace Rawaq.Application.Features.Files.Common;

/// <summary>Reads an uploaded file into memory without ever holding more than its limit (shared by the attachments of part 15 and the product media of part 28).</summary>
internal static class UploadReader
{
    /// <summary>The whole content, or null when it is longer than <paramref name="max"/> (read at most one chunk past it).</summary>
    public static async Task<byte[]?> ReadAsync(Stream content, long max, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = await content.ReadAsync(chunk, ct)) > 0)
        {
            total += read;
            if (total > max)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
