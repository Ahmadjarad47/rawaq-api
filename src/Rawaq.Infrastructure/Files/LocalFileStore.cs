using Rawaq.Application.Abstractions.Files;

namespace Rawaq.Infrastructure.Files;

/// <summary>
/// The default <see cref="IFileStore"/>: a folder on the local disk (a docker volume in compose). A write goes to a temporary file first and is then moved in place, so a reader never sees half a file.
/// A key is checked (<see cref="StorageKeys"/>: lower-case letters, digits, <c>/ . _ -</c>, no <c>..</c>) and must stay under the root.
/// </summary>
public sealed class LocalFileStore : IFileStore, IFileStoreProbe
{
    private readonly string _root;

    public LocalFileStore(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }

    public async Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await stream.WriteAsync(content, cancellationToken);
        }

        File.Move(temporary, path, overwrite: true);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        var path = PathOf(key);
        return Task.FromResult<Stream?>(File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null);
    }

    /// <summary>
    /// The files under the folder of the prefix (up to its last <c>/</c>) whose key starts with the prefix, as S3 matches it; none when that folder does not exist. A write still in progress
    /// (its <c>.tmp</c> file) and a file removed while listing are left out.
    /// </summary>
    public Task<IReadOnlyList<StoredObject>> ListAsync(string prefix, CancellationToken cancellationToken)
    {
        StorageKeys.EnsureSafePrefix(prefix);
        var slash = prefix.LastIndexOf('/');
        var folder = slash < 0 ? _root : PathOf(prefix[..(slash + 1)]);
        var objects = new List<StoredObject>();
        if (Directory.Exists(folder))
        {
            foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var key = Path.GetRelativePath(_root, path).Replace(Path.DirectorySeparatorChar, '/');
                var file = new FileInfo(path);
                if (key.StartsWith(prefix, StringComparison.Ordinal) && !key.EndsWith(".tmp", StringComparison.Ordinal) && file.Exists)
                {
                    objects.Add(new StoredObject(key, file.Length, new DateTimeOffset(file.LastWriteTimeUtc)));
                }
            }
        }

        return Task.FromResult<IReadOnlyList<StoredObject>>(objects);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        var path = PathOf(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Writes one byte to a new file in the root and removes it on close: the folder (the docker volume) is there and writable. The name ends in <c>.tmp</c>, so a listing never shows
    /// it even if the process dies before the file goes.
    /// </summary>
    public async Task ProbeAsync(CancellationToken cancellationToken)
    {
        var path = Path.Combine(_root, "probe-" + Guid.NewGuid().ToString("N") + ".tmp");
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await stream.WriteAsync(new byte[] { 1 }, cancellationToken);
    }

    /// <summary>The full path of a key under the root; an unsafe key throws (keys are made by the server, so this is a bug, not a user error).</summary>
    public string PathOf(string key)
    {
        StorageKeys.EnsureSafe(key);
        var path = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Storage key '{key}' leaves the root.", nameof(key));
        }

        return path;
    }
}
