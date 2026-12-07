using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Infrastructure.Persistence.Interceptors;

namespace Rawaq.Infrastructure.Persistence.Outbox;

/// <summary>
/// Inserts <c>outbox.messages</c> rows on the context's own connection and transaction, so they commit (or roll back) together
/// with the business change, and wakes this instance's processor once that transaction has committed (nothing on a rollback).
/// Deliberately no <c>pg_notify</c> in the transaction (see <see cref="OutboxSignal"/>).
/// </summary>
public static class OutboxWriter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task WriteAsync(
        DbContext db,
        OutboxSignal signal,
        IReadOnlyCollection<(string Type, ChangeNotification Payload)> messages,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (messages.Count == 0)
        {
            return;
        }

        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = (NpgsqlConnection)db.Database.GetDbConnection();
            var batch = new NpgsqlBatch(connection)
            {
                Transaction = db.Database.CurrentTransaction?.GetDbTransaction() as NpgsqlTransaction,
            };

            foreach (var (type, payload) in messages)
            {
                var command = new NpgsqlBatchCommand(
                    "INSERT INTO outbox.messages (id, type, payload, occurred_at, attempts) VALUES ($1, $2, $3, $4, 0)");
                command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = Guid.CreateVersion7() });
                command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = type });
                command.Parameters.Add(new NpgsqlParameter
                {
                    NpgsqlDbType = NpgsqlDbType.Jsonb,
                    Value = JsonSerializer.Serialize(payload, Json),
                });
                command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = now.ToUniversalTime() });
                batch.BatchCommands.Add(command);
            }

            await using (batch)
            {
                await batch.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        if (db.Database.CurrentTransaction is not null && db is IAfterCommitScope scope)
        {
            scope.RunAfterCommit(() =>
            {
                signal.Notify();
                return Task.CompletedTask;
            });
        }
        else
        {
            signal.Notify();
        }
    }
}
