using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// R8: drains the queue every second (or at 1000 rows) into <c>analytics.page_hits</c> with one binary <c>COPY</c> per batch. A failed batch is retried three times with
/// a growing wait, then dropped and logged; what is still queued when the application stops is written before it exits.
/// </summary>
public sealed partial class PageHitBatchWriter(
    NpgsqlDataSource dataSource,
    PageHitChannel queue,
    IOptions<AnalyticsOptions> options,
    ILogger<PageHitBatchWriter> logger) : BackgroundService
{
    private const string CopyStatement =
        "COPY analytics.page_hits (id, at, day, session_id, page, source, device, region, step, new_session) FROM STDIN (FORMAT BINARY)";

    private long _flushes;
    private long _written;
    private long _lostBatches;

    /// <summary>Successful COPY operations so far.</summary>
    public long Flushes => Interlocked.Read(ref _flushes);

    public long Written => Interlocked.Read(ref _written);

    public long LostBatches => Interlocked.Read(ref _lostBatches);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var reader = queue.Channel.Reader;
        var batch = new List<QueuedHit>(settings.BatchSize);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                batch.Clear();
                if (!await reader.WaitToReadAsync(stoppingToken))
                {
                    break;
                }

                var deadline = DateTime.UtcNow.AddMilliseconds(settings.FlushMilliseconds);
                while (batch.Count < settings.BatchSize)
                {
                    while (batch.Count < settings.BatchSize && reader.TryRead(out var item))
                    {
                        batch.Add(item);
                    }

                    var remaining = deadline - DateTime.UtcNow;
                    if (batch.Count >= settings.BatchSize || remaining <= TimeSpan.Zero)
                    {
                        break;
                    }

                    using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    wait.CancelAfter(remaining);
                    try
                    {
                        if (!await reader.WaitToReadAsync(wait.Token))
                        {
                            break;
                        }
                    }
                    catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }
                }

                await FlushAsync(batch);
            }
        }
        catch (OperationCanceledException)
        {
            // stopping: the rest is written below
        }

        // R8: what is still queued (and what was collected when the stop came) goes to the database before the process exits.
        while (reader.TryRead(out var rest))
        {
            batch.Add(rest);
            if (batch.Count >= settings.BatchSize)
            {
                await FlushAsync(batch);
                batch.Clear();
            }
        }

        await FlushAsync(batch);
    }

    /// <summary>Writes the rows with COPY (three attempts); the list is emptied.</summary>
    public async Task FlushAsync(List<QueuedHit> batch)
    {
        if (batch.Count == 0)
        {
            return;
        }

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await using var connection = await dataSource.OpenConnectionAsync(CancellationToken.None);
                await using var importer = await connection.BeginBinaryImportAsync(CopyStatement, CancellationToken.None);
                foreach (var (hit, newSession) in batch)
                {
                    await importer.StartRowAsync(CancellationToken.None);
                    await importer.WriteAsync(hit.Id, NpgsqlDbType.Uuid, CancellationToken.None);
                    await importer.WriteAsync(hit.At, NpgsqlDbType.TimestampTz, CancellationToken.None);
                    await importer.WriteAsync(hit.Day, NpgsqlDbType.Date, CancellationToken.None);
                    await importer.WriteAsync(hit.SessionId, NpgsqlDbType.Text, CancellationToken.None);
                    await importer.WriteAsync(hit.Page, NpgsqlDbType.Text, CancellationToken.None);
                    await importer.WriteAsync(hit.Source, NpgsqlDbType.Text, CancellationToken.None);
                    await importer.WriteAsync(hit.Device, NpgsqlDbType.Text, CancellationToken.None);
                    await importer.WriteAsync(hit.Region, NpgsqlDbType.Text, CancellationToken.None);
                    await importer.WriteAsync(hit.Step, NpgsqlDbType.Text, CancellationToken.None);
                    await importer.WriteAsync(newSession, NpgsqlDbType.Boolean, CancellationToken.None);
                }

                await importer.CompleteAsync(CancellationToken.None);
                Interlocked.Increment(ref _flushes);
                Interlocked.Add(ref _written, batch.Count);
                batch.Clear();
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogAttemptFailed(logger, ex, attempt, batch.Count);
                if (attempt < 3)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200 * Math.Pow(2, attempt - 1)), CancellationToken.None);
                }
            }
        }

        Interlocked.Increment(ref _lostBatches);
        LogBatchDropped(logger, batch.Count);
        batch.Clear();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Writing {Count} page hits failed (attempt {Attempt})")]
    private static partial void LogAttemptFailed(ILogger logger, Exception exception, int attempt, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "A batch of {Count} page hits was dropped after three failed attempts")]
    private static partial void LogBatchDropped(ILogger logger, int count);
}
