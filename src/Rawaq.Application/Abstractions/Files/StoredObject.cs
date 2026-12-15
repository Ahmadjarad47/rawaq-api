namespace Rawaq.Application.Abstractions.Files;

/// <summary>One object of the store as <see cref="IFileStore.ListAsync"/> sees it (spec 28 section 2.3): its key, its size in bytes and when it was last written.</summary>
public sealed record StoredObject(string Key, long Size, DateTimeOffset LastModified);
