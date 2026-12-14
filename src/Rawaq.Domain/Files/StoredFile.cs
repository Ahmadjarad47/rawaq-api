namespace Rawaq.Domain.Files;

/// <summary>
/// A file already written to the store (R9): the key, the stored type and size, its SHA-256 (lower-case hex), the key of its thumbnail (null for a PDF) and the size in pixels of an image.
/// </summary>
public sealed record StoredFile(string StorageKey, string ContentType, long Size, string Sha256, string? ThumbnailKey, int? Width, int? Height);
