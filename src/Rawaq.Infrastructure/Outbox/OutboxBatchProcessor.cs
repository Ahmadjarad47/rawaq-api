using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;

namespace Rawaq.Infrastructure.Outbox;

/// <summary>Result of one batch: rows published, and whether publishing failed (the rows stay for the next try).</summary>
public sealed record BatchResult(int Published, bool Failed);

/// <summary>
/// Publishes one batch: in a transaction, <c>SELECT ... FOR UPDATE SKIP LOCKED</c> the oldest unprocessed rows, append them to the
/// stream, mark them processed, commit. Two processors never take the same row. A crash between the append and the commit
/// republishes the batch (delivery is at least once; clients ignore a repeated event id). A publish failure records the error and
/// leaves the rows unprocessed; nothing is thrown.
/// </summary>
public sealed partial class OutboxBatchProcessor(
    NpgsqlDataSource dataSource,
    IStreamPublisher publisher,
    IOptions<EventsOptions> options,
    ILogger<OutboxBatchProcessor> logger)
{
    private const string SelectSql = """
        SELECT id, type, payload::text, occurred_at FROM outbox.messages
        WHERE processed_at IS NULL ORDER BY occurred_at, id LIMIT $1 FOR UPDATE SKIP LOCKED
        """;

    public async Task<BatchResult> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var rows = new List<OutboxRow>();
        await using (var select = new NpgsqlCommand(SelectSql, connection, transaction))
        {
            select.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Integer, Value = options.Value.BatchSize });
            await using var reader = await select.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(new OutboxRow(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetFieldValue<DateTimeOffset>(3)));
            }
        }

        if (rows.Count == 0)
        {
            return new BatchResult(0, false);
        }

        var ids = rows.Select(r => r.Id).ToArray();
        try
        {
            await publisher.PublishAsync(rows, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogPublishFailed(logger, ex, rows.Count);
            await using var fail = new NpgsqlCommand(
                "UPDATE outbox.messages SET attempts = attempts + 1, error = $2 WHERE id = ANY($1)", connection, transaction);
            fail.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Uuid, Value = ids });
            fail.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = ex.Message });
            await fail.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new BatchResult(0, true);
        }

        await using var mark = new NpgsqlCommand(
            "UPDATE outbox.messages SET processed_at = now(), error = NULL WHERE id = ANY($1)", connection, transaction);
        mark.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Uuid, Value = ids });
        await mark.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BatchResult(rows.Count, false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Publishing {Count} outbox rows to the stream failed; they stay queued")]
    private static partial void LogPublishFailed(ILogger logger, Exception exception, int count);
}
