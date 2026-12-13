namespace Rawaq.Application.Abstractions.Files;

/// <summary>
/// Where the bytes of the attachments live (spec 15 section 2.3): a local disk volume by default, an S3-compatible bucket behind configuration. Keys are made by the server only
/// (<c>AttachmentKeys</c>); nothing in the store is public, every read goes through the API.
/// </summary>
public interface IFileStore
{
    /// <summary>Writes the whole content under the key (a temporary file then a move on disk, so no half-written file is ever seen).</summary>
    Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken);

    /// <summary>The content of a key, or null when there is none.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken);

    /// <summary>Removes a key; a missing key is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken);
}
