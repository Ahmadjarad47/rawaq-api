using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Infrastructure.Persistence.Numbering;

/// <summary>
/// <see cref="INumberAllocator"/> with one upsert: <c>INSERT ... ON CONFLICT DO UPDATE ... RETURNING value</c>.
/// The row lock serialises concurrent creators of the same scope until their transaction ends, so there are no gaps.
/// </summary>
public sealed class NumberAllocator(ApplicationDbContext db) : INumberAllocator
{
    private const string Sql = """
        INSERT INTO numbering.counters (scope, year, value) VALUES ($1, $2, 1)
        ON CONFLICT (scope, year) DO UPDATE SET value = numbering.counters.value + 1
        RETURNING value
        """;

    public async Task<long> NextAsync(string scope, short year = 0, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is not { } transaction)
        {
            throw new InvalidOperationException("INumberAllocator must run inside the creating transaction (IUnitOfWork.InTransactionAsync).");
        }

        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        await using var command = new NpgsqlCommand(Sql, connection, (NpgsqlTransaction)transaction.GetDbTransaction());
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = scope });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Smallint, Value = year });
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}
