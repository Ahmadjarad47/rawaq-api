using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Infrastructure.Outbox;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Catalog;

/// <summary>
/// R16 (spec 28, decision 15): daily at 03:30 Kuwait (00:30 UTC), on one instance only (a session advisory lock). A background service of its own, not a daily task, because it deletes from the store.
/// (1) Media rows soft-deleted more than 30 days ago are deleted and saved first, then their files; a file that fails to go stays as an orphan for (2), so no row ever points at a missing file.
/// (2) A key under <c>catalog/</c> whose media id has no row (live or soft-deleted) and that is older than 24 hours is deleted: the files of a product deleted by CASCADE and of an upload whose row
/// failed (R10). A key that does not read as <c>catalog/{productId}/{mediaId}/…</c> is logged and never deleted. At most 500 rows and 500 keys per run.
/// </summary>
public sealed partial class CatalogMediaSweeper(
    IServiceScopeFactory scopes,
    NpgsqlDataSource dataSource,
    IClock clock,
    IOptions<EventsOptions> options,
    ILogger<CatalogMediaSweeper> logger) : BackgroundService
{
    private const long LockKey = 7_301_028;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessorEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = clock.UtcNow;
                var next = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 30, 0, TimeSpan.Zero);
                if (next <= now)
                {
                    next = next.AddDays(1);
                }

                await Task.Delay(next - now, stoppingToken);
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex);
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
    }

    /// <summary>One sweep: the rows purged (step 1) and the orphan keys deleted (step 2); (0, 0) when another instance holds the lock.</summary>
    public async Task<SweepResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        if (!await AdvisoryAsync(connection, "SELECT pg_try_advisory_lock($1)", cancellationToken))
        {
            return new SweepResult(0, 0);
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var store = scope.ServiceProvider.GetRequiredService<IFileStore>();
            var now = clock.UtcNow;
            var purged = await PurgeAsync(db, store, now.AddDays(-ProductMediaLimits.PurgeAfterDays), cancellationToken);
            var orphans = await SweepOrphansAsync(db, store, now.AddHours(-ProductMediaLimits.OrphanAfterHours), cancellationToken);
            return new SweepResult(purged, orphans);
        }
        finally
        {
            await AdvisoryAsync(connection, "SELECT pg_advisory_unlock($1)", CancellationToken.None);
        }
    }

    /// <summary>Step 1: the rows go (saved) before their files; a file that fails to go is left for step 2.</summary>
    private async Task<int> PurgeAsync(ApplicationDbContext db, IFileStore store, DateTimeOffset before, CancellationToken cancellationToken)
    {
        var expired = await db.ProductMedia
            .Where(m => m.DeletedAt != null && m.DeletedAt < before)
            .OrderBy(m => m.DeletedAt)
            .Take(ProductMediaLimits.MaxPerSweep)
            .ToListAsync(cancellationToken);
        if (expired.Count == 0)
        {
            return 0;
        }

        db.ProductMedia.RemoveRange(expired);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var media in expired)
        {
            foreach (var variant in MediaVariants.For(media.Kind))
            {
                await TryDeleteAsync(store, ProductMediaKeys.For(media.ProductId, media.Id, variant), cancellationToken);
            }
        }

        return expired.Count;
    }

    /// <summary>Step 2: the keys older than <paramref name="before"/> whose media id has no row at all, oldest first.</summary>
    private async Task<int> SweepOrphansAsync(ApplicationDbContext db, IFileStore store, DateTimeOffset before, CancellationToken cancellationToken)
    {
        var candidates = new List<(StoredObject Object, Guid MediaId)>();
        foreach (var stored in await store.ListAsync(ProductMediaKeys.Root, cancellationToken))
        {
            if (MediaIdOf(stored.Key) is not { } mediaId)
            {
                LogForeignKey(logger, stored.Key);
            }
            else if (stored.LastModified < before)
            {
                candidates.Add((stored, mediaId));
            }
        }

        if (candidates.Count == 0)
        {
            return 0;
        }

        var ids = candidates.Select(c => c.MediaId).Distinct().ToList();
        var withRow = (await db.ProductMedia.Where(m => ids.Contains(m.Id)).Select(m => m.Id).ToListAsync(cancellationToken)).ToHashSet();
        var orphans = candidates
            .Where(c => !withRow.Contains(c.MediaId))
            .OrderBy(c => c.Object.LastModified)
            .ThenBy(c => c.Object.Key, StringComparer.Ordinal)
            .Take(ProductMediaLimits.MaxPerSweep);

        var deleted = 0;
        foreach (var orphan in orphans)
        {
            if (await TryDeleteAsync(store, orphan.Object.Key, cancellationToken))
            {
                deleted++;
            }
        }

        return deleted;
    }

    /// <summary>The media id of a key <c>catalog/{productId:N}/{mediaId:N}/…</c>, or null for any other shape.</summary>
    private static Guid? MediaIdOf(string key)
    {
        var parts = key[ProductMediaKeys.Root.Length..].Split('/');
        return parts.Length >= 3 && Guid.TryParseExact(parts[0], "N", out _) && Guid.TryParseExact(parts[1], "N", out var mediaId) ? mediaId : null;
    }

    /// <summary>A store failure is logged and skipped: the key is tried again on the next run.</summary>
    private async Task<bool> TryDeleteAsync(IFileStore store, string key, CancellationToken cancellationToken)
    {
        try
        {
            await store.DeleteAsync(key, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogDeleteFailed(logger, key, ex);
            return false;
        }
    }

    private static async Task<bool> AdvisoryAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Catalogue media sweep failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Catalogue media sweep could not delete {Key}; it is tried again on the next run")]
    private static partial void LogDeleteFailed(ILogger logger, string key, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Catalogue media sweep left {Key} alone: it is not a product media key")]
    private static partial void LogForeignKey(ILogger logger, string key);
}
