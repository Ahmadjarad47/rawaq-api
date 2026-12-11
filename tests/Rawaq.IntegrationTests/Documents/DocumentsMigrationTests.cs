using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Documents;

/// <summary>S13.15: the Documents migration on a database that already has payments gives each one a unique receipt number and sets the counter.</summary>
[Collection(ApiCollection.Name)]
public sealed class DocumentsMigrationTests(ApiFactory factory)
{
    private const string PreviousMigration = "20261207161913_AuthLockout";

    [Fact]
    public async Task S13_15_the_migration_numbers_the_existing_payments_per_year_in_order_and_sets_the_counter()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = "rawaq_documents_migration" }.ConnectionString;
        await factory.ExecuteAsync("DROP DATABASE IF EXISTS rawaq_documents_migration WITH (FORCE);");
        await factory.ExecuteAsync("CREATE DATABASE rawaq_documents_migration;");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new ApplicationDbContext(options);
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(PreviousMigration);
        await db.Database.ExecuteSqlRawAsync(
            """
            SET session_replication_role = replica;
            INSERT INTO sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, total, paid, door_count, stage_changed_at, created_at)
            VALUES ('00000000-0000-7000-8000-0000000000a1', 'ORD-2025-00001', '00000000-0000-7000-8000-0000000000c1', 'site', 'pending', 0, '2025-12-01', '2025-12-20', 100, 70, 1, now(), now()),
                   ('00000000-0000-7000-8000-0000000000a2', 'ORD-2026-00001', '00000000-0000-7000-8000-0000000000c1', 'site', 'pending', 0, '2026-01-05', '2026-01-20', 100, 30, 1, now(), now());
            INSERT INTO sales.order_payments (id, order_id, amount, paid_on, method, created_at) VALUES
              ('00000000-0000-7000-8000-0000000000b3', '00000000-0000-7000-8000-0000000000a2', 30, '2026-01-06', 'cash',     '2026-01-06 10:00:00+03'),
              ('00000000-0000-7000-8000-0000000000b1', '00000000-0000-7000-8000-0000000000a1', 40, '2025-12-02', 'cash',     '2025-12-02 10:00:00+03'),
              ('00000000-0000-7000-8000-0000000000b2', '00000000-0000-7000-8000-0000000000a1', 30, '2025-12-03', 'transfer', '2025-12-03 10:00:00+03');
            SET session_replication_role = DEFAULT;
            """);

        await migrator.MigrateAsync();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var numbers = new Dictionary<string, string>();
        await using (var command = new NpgsqlCommand("SELECT id::text, receipt_no FROM sales.order_payments", connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                numbers[reader.GetString(0)] = reader.GetString(1);
            }
        }

        Assert.Equal("RCT-2025-00001", numbers["00000000-0000-7000-8000-0000000000b1"]);
        Assert.Equal("RCT-2025-00002", numbers["00000000-0000-7000-8000-0000000000b2"]);
        Assert.Equal("RCT-2026-00001", numbers["00000000-0000-7000-8000-0000000000b3"]);
        Assert.Equal(3, numbers.Values.Distinct().Count());
        await using var counters = new NpgsqlCommand("SELECT year, value FROM numbering.counters WHERE scope = 'receipt' ORDER BY year", connection);
        await using var rows = await counters.ExecuteReaderAsync();
        var found = new List<(short Year, long Value)>();
        while (await rows.ReadAsync())
        {
            found.Add((rows.GetInt16(0), rows.GetInt64(1)));
        }

        Assert.Equal([((short)2025, 2L), ((short)2026, 1L)], found);
        await rows.CloseAsync();
        await using var nullable = new NpgsqlCommand("SELECT is_nullable FROM information_schema.columns WHERE table_schema = 'sales' AND table_name = 'order_payments' AND column_name = 'receipt_no'", connection);
        Assert.Equal("NO", (string?)await nullable.ExecuteScalarAsync());
        Assert.False(db.Database.HasPendingModelChanges(), "Entities changed without a migration.");
    }
}
