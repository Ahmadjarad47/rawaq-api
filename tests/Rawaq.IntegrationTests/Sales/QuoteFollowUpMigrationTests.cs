using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S22.19: the migration on a database that already has quotes.</summary>
[Collection(ApiCollection.Name)]
public sealed class QuoteFollowUpMigrationTests(ApiFactory factory)
{
    private const string PreviousMigration = "20261211161809_ContractProjects";

    [Fact]
    public async Task S22_19_every_old_quote_gets_a_validity_and_the_open_ones_a_follow_up_counted_from_their_kuwait_creation_day()
    {
        var name = "rawaq_p22_" + Guid.NewGuid().ToString("N")[..8];
        var admin = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = "postgres" }.ConnectionString;
        await using (var connection = new NpgsqlConnection(admin))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await create.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = name }.ConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new ApplicationDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync(PreviousMigration);

        // 2026-12-01 22:30 UTC is 2026-12-02 01:30 in Kuwait: the creation day is the 2nd.
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO sales.quotes (id, no, customer_name, phone, source, status, total, door_count, status_changed_at, created_at) VALUES
              ('00000000-0000-7000-8000-0000000000a1', 'Q-9001', 'جديد', '+965 9955 1234', 'contact', 'new', 0, 0, '2026-12-01T22:30:00Z', '2026-12-01T22:30:00Z'),
              ('00000000-0000-7000-8000-0000000000a2', 'Q-9002', 'تم التواصل', '+965 9955 1235', 'contact', 'contacted', 0, 0, '2026-12-01T22:30:00Z', '2026-12-01T22:30:00Z'),
              ('00000000-0000-7000-8000-0000000000a3', 'Q-9003', 'خاسر', '+965 9955 1236', 'contact', 'lost', 0, 0, '2026-12-01T22:30:00Z', '2026-12-01T22:30:00Z');
            """);

        await db.Database.MigrateAsync();

        var rows = await db.Database.SqlQueryRaw<string>(
            "SELECT no || '|' || valid_until::text || '|' || COALESCE(follow_up_at::text, '-') || '|' || COALESCE(lost_reason, '-') || '|' || reminders_sent::text AS \"Value\" FROM sales.quotes ORDER BY no").ToListAsync();
        Assert.Equal(["Q-9001|2026-12-16|2026-12-04|-|0", "Q-9002|2026-12-16|2026-12-04|-|0", "Q-9003|2026-12-16|-|-|0"], rows);
        Assert.False(db.Database.HasPendingModelChanges());

        await db.Database.EnsureDeletedAsync();
    }
}
