using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Domain.Files;

namespace Rawaq.Infrastructure.Files.Migration;

/// <summary>
/// Spec 28 section 2.6: moves the Part 15 files (photos, documents and signatures of real customers) from one store to the other under the same keys, and proves every copy.
/// <list type="bullet">
/// <item>It walks the rows of <c>files.attachments</c>, live and soft-deleted, not the folder. The main file of a row is copied unless the target already holds the row's size and sha256, and is
/// then read back from the target: its sha256 must be the row's. The thumbnail is compared with the sha256 of the source's bytes.</item>
/// <item>Then every key of the source that no row names is copied as an orphan, the same way as a thumbnail: nothing is left behind.</item>
/// <item>Run again, it copies only what is missing or different. With <c>verifyOnly</c> it copies nothing and reports what a copy would have to fix.</item>
/// <item><c>rowsOnly</c> (which implies <c>verifyOnly</c>) is the last check of section 2.6 step 6, long after the switch: the rows are checked as always, but an orphan of the source that the
/// target lacks is only a note, not a missing file. By then the clean-up (R17) and the catalogue sweeper have rightly deleted files from the bucket (and their rows) that the read-only volume
/// still holds; the step 3 run, without <c>rowsOnly</c>, is the one that proved every orphan was copied. An orphan the target holds with other bytes is still a mismatch.</item>
/// <item>A key the source does not have is a problem only when the target does not hold it either: after the switch, a new upload is in the bucket only, and nothing of it is lost.</item>
/// <item>The source is listed here and then only read: the <see cref="Pass"/> that does the work is handed the source's read method and nothing else, so it cannot write to the source or
/// delete from it. Nothing is deleted anywhere; the only write is <see cref="IFileStore.SaveAsync"/> on the target.</item>
/// </list>
/// One file at a time: a check streams the bytes through SHA-256, and a copy holds the one file in memory (the store's save takes the bytes). A failure on one key is reported and the run goes on.
/// </summary>
public sealed partial class FilesMigrator(IApplicationDbContext db, ILogger log)
{
    public Task<FilesMigrationReport> RunAsync(IFileStore source, IFileStore target, bool verifyOnly, CancellationToken ct) =>
        RunAsync(source, target, verifyOnly, rowsOnly: false, ct);

    /// <summary>The same run; <paramref name="rowsOnly"/> checks without writing (it implies <paramref name="verifyOnly"/>) and lists the orphans the target lacks as notes.</summary>
    public async Task<FilesMigrationReport> RunAsync(IFileStore source, IFileStore target, bool verifyOnly, bool rowsOnly, CancellationToken ct)
    {
        verifyOnly |= rowsOnly;
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (ReferenceEquals(source, target))
        {
            throw new ArgumentException("The source and the target are the same store.", nameof(target));
        }

        // The rows before the listings: a file uploaded in between is at worst copied as an orphan, never reported as a row without its file.
        var rows = await db.Attachments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(a => a.CreatedAt)
            .ThenBy(a => a.Id)
            .Select(a => new Row(a.Id, a.StorageKey, a.ThumbnailKey, a.Sha256, a.Size, a.ContentType))
            .ToListAsync(ct);
        var inSource = await source.ListAsync(string.Empty, ct);
        var inTarget = (await target.ListAsync(string.Empty, ct)).ToDictionary(o => o.Key, o => o.Size, StringComparer.Ordinal);
        LogStarted(log, rows.Count, inSource.Count, inTarget.Count, verifyOnly, rowsOnly);

        var pass = new Pass(source.OpenReadAsync, target, inTarget, verifyOnly, ct);
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            named.Add(row.StorageKey);
            await pass.MainAsync(row.StorageKey, row.Sha256, row.Size, row.ContentType, $"attachment {row.Id}");
            if (row.ThumbnailKey is { } thumbnail)
            {
                named.Add(thumbnail);
                await pass.FileAsync(thumbnail, AttachmentLimits.Jpeg, $"thumbnail of attachment {row.Id}");
            }
        }

        var orphans = inSource.Select(o => o.Key).Where(key => !named.Contains(key)).Order(StringComparer.Ordinal).ToList();
        foreach (var key in orphans)
        {
            if (rowsOnly && !inTarget.ContainsKey(key))
            {
                pass.Note(key, "orphan", "not in the target: purged after the switch or never copied; the step 3 run verified every orphan");
            }
            else
            {
                await pass.FileAsync(key, ContentTypeOf(key), "orphan");
            }
        }

        var report = pass.Report(orphans.Count);
        LogFinished(log, report.Ok ? LogLevel.Information : LogLevel.Warning, report.Summary);
        return report;
    }

    /// <summary>The type an orphan is stored with in the bucket (the API never serves an object by it; the row or the media variant says the type).</summary>
    private static string ContentTypeOf(string key) => Path.GetExtension(key) switch
    {
        ".jpg" => AttachmentLimits.Jpeg,
        ".png" => AttachmentLimits.Png,
        ".pdf" => AttachmentLimits.Pdf,
        ".webp" => "image/webp",
        ".glb" => "model/gltf-binary",
        _ => "application/octet-stream",
    };

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "files migrate: {Rows} attachment rows, {SourceKeys} keys in the source, {TargetKeys} in the target, verify only: {VerifyOnly}, rows only: {RowsOnly}")]
    private static partial void LogStarted(ILogger logger, int rows, int sourceKeys, int targetKeys, bool verifyOnly, bool rowsOnly);

    [LoggerMessage(Message = "files migrate: {Summary}")]
    private static partial void LogFinished(ILogger logger, LogLevel level, string summary);

    private sealed record Row(Guid Id, string StorageKey, string? ThumbnailKey, string Sha256, long Size, string ContentType);

    private sealed record Hashed(string Sha256, long Length);

    /// <summary>One run's work and counts. It holds the source's read method only, never the source store itself.</summary>
    private sealed class Pass(
        Func<string, CancellationToken, Task<Stream?>> readSource,
        IFileStore target,
        IReadOnlyDictionary<string, long> inTarget,
        bool verifyOnly,
        CancellationToken ct)
    {
        private readonly List<string> _problems = [];
        private readonly List<string> _notes = [];
        private int _copied;
        private int _skipped;
        private int _missing;
        private int _mismatched;

        public FilesMigrationReport Report(int orphans) => new(_copied, _skipped, _missing, _mismatched, orphans, _problems) { Notes = _notes };

        /// <summary>A line worth reading that is not a problem: it counts as nothing and does not fail the run.</summary>
        public void Note(string key, string what, string detail) => _notes.Add($"info {key} ({what}): {detail}");

        /// <summary>The main file of a row: its sha256 is known, so a target holding the row's size and sha256 is right whatever the source holds, and a copy must come out as the row's.</summary>
        public Task MainAsync(string key, string sha256, long size, string contentType, string what) => GuardAsync(key, what, async () =>
        {
            if (inTarget.TryGetValue(key, out var targetSize))
            {
                var targetCopy = targetSize == size ? await HashAsync(target.OpenReadAsync, key) : null;
                if (targetCopy?.Sha256 == sha256)
                {
                    _skipped++;
                    return;
                }

                if (verifyOnly)
                {
                    Mismatch(key, what, targetCopy is null ? $"the target holds {targetSize} bytes, the row {size}" : $"the target's sha256 is {targetCopy.Sha256}, the row's {sha256}");
                    return;
                }
            }
            else if (verifyOnly)
            {
                Miss(key, what, "not in the target");
                return;
            }

            await CopyAsync(key, contentType, sha256, what);
        });

        /// <summary>A thumbnail or an orphan: no row holds its sha256, so the target must hold the source's bytes. When the source has none, the target's copy stands.</summary>
        public Task FileAsync(string key, string contentType, string what) => GuardAsync(key, what, async () =>
        {
            if (inTarget.TryGetValue(key, out var targetSize))
            {
                var sourceCopy = await HashAsync(readSource, key);
                if (sourceCopy is null)
                {
                    _skipped++;
                    return;
                }

                var targetCopy = sourceCopy.Length == targetSize ? await HashAsync(target.OpenReadAsync, key) : null;
                if (targetCopy?.Sha256 == sourceCopy.Sha256)
                {
                    _skipped++;
                    return;
                }

                if (verifyOnly)
                {
                    Mismatch(key, what, $"the target's copy differs from the source's (sha256 {sourceCopy.Sha256}, {sourceCopy.Length} bytes)");
                    return;
                }
            }
            else if (verifyOnly)
            {
                Miss(key, what, "not in the target");
                return;
            }

            await CopyAsync(key, contentType, null, what);
        });

        /// <summary>Writes the source's bytes to the target, then reads them back and compares their sha256 with the row's, or with the source's when there is no row hash.</summary>
        private async Task CopyAsync(string key, string contentType, string? rowSha256, string what)
        {
            var content = await ReadAllAsync(key);
            if (content is null)
            {
                Miss(key, what, inTarget.ContainsKey(key) ? "not in the source, and the target's copy is not the right one" : "not in the source nor in the target");
                return;
            }

            var expected = rowSha256 ?? Convert.ToHexStringLower(SHA256.HashData(content));
            await target.SaveAsync(key, content, contentType, ct);
            _copied++;
            var written = await HashAsync(target.OpenReadAsync, key);
            if (written is null)
            {
                Miss(key, what, "not in the target after the copy");
            }
            else if (written.Sha256 != expected)
            {
                Mismatch(key, what, $"copied, but the target's sha256 is {written.Sha256} and the {(rowSha256 is null ? "source's" : "row's")} {expected}");
            }
        }

        /// <summary>The whole source file in one array of its exact size (both stores tell the size before the bytes), or null when the source has no such key.</summary>
        private async Task<byte[]?> ReadAllAsync(string key)
        {
            await using var content = await readSource(key, ct);
            if (content is null)
            {
                return null;
            }

            var length = content.KnownLength();
            if (length < 0)
            {
                throw new NotSupportedException("The source did not tell the size of the file.");
            }

            var bytes = new byte[length];
            await content.ReadExactlyAsync(bytes, ct);
            return bytes;
        }

        /// <summary>The sha256 and size of a key, streamed (never held in memory), or null when the store has no such key.</summary>
        private async Task<Hashed?> HashAsync(Func<string, CancellationToken, Task<Stream?>> open, string key)
        {
            await using var content = await open(key, ct);
            if (content is null)
            {
                return null;
            }

            var length = content.KnownLength();
            return new Hashed(Convert.ToHexStringLower(await SHA256.HashDataAsync(content, ct)), length);
        }

        /// <summary>A failure on one key (an unreadable file, a lost connection) is reported as missing for that key, and the run goes on with the next.</summary>
        private async Task GuardAsync(string key, string what, Func<Task> work)
        {
            try
            {
                await work();
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                Miss(key, what, "failed: " + ex.Message.ReplaceLineEndings(" "));
            }
        }

        private void Miss(string key, string what, string detail)
        {
            _missing++;
            _problems.Add($"missing {key} ({what}): {detail}");
        }

        private void Mismatch(string key, string what, string detail)
        {
            _mismatched++;
            _problems.Add($"mismatched {key} ({what}): {detail}");
        }
    }
}
