using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>S27.20: the OrderTracking migration on a database that already has orders gives each a unique tracking token and each order past stage 0 one history row (0 to its stage at its last change).</summary>
[Collection(ApiCollection.Name)]
public sealed class TrackingMigrationTests(ApiFactory factory)
{
    private const string PreviousMigration = "20261212083907_Reviews";

    [Fact]
    public async Task S27_20_the_migration_gives_every_order_a_unique_token_and_one_history_row_past_stage_0()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = "rawaq_tracking_migration" }.ConnectionString;
        await factory.ExecuteAsync("DROP DATABASE IF EXISTS rawaq_tracking_migration WITH (FORCE);");
        await factory.ExecuteAsync("CREATE DATABASE rawaq_tracking_migration;");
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
            INSERT INTO sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, total, paid, door_count, stage_changed_at, created_at) VALUES
              ('00000000-0000-7000-8000-0000000000a1', 'ORD-2026-00001', '00000000-0000-7000-8000-0000000000c1', 'site', 'pending', 0, '2026-02-01', '2026-02-20', 100, 0, 1, '2026-02-01 08:00:00+00', now()),
              ('00000000-0000-7000-8000-0000000000a2', 'ORD-2026-00002', '00000000-0000-7000-8000-0000000000c1', 'site', 'in-progress', 3, '2026-02-01', '2026-02-20', 100, 0, 2, '2026-02-15 09:00:00+00', now()),
              ('00000000-0000-7000-8000-0000000000a3', 'ORD-2026-00003', '00000000-0000-7000-8000-0000000000c1', 'site', 'cancelled', 5, '2026-02-01', '2026-02-20', 100, 0, 1, '2026-04-01 09:00:00+00', now());
            SET session_replication_role = DEFAULT;
            """);

        await migrator.MigrateAsync();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        async Task<string> ScalarAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            return Convert.ToString(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        }

        Assert.Equal("3", await ScalarAsync("SELECT count(DISTINCT tracking_token) FROM sales.orders WHERE tracking_token ~ '^[0-9a-f]{32}$'"));
        Assert.Equal("2", await ScalarAsync("SELECT count(*) FROM sales.order_stage_events"));
        Assert.Equal("0", await ScalarAsync("SELECT count(*) FROM sales.order_stage_events WHERE order_id = '00000000-0000-7000-8000-0000000000a1'"));
        Assert.Equal("0-3", await ScalarAsync("SELECT from_stage || '-' || to_stage FROM sales.order_stage_events WHERE order_id = '00000000-0000-7000-8000-0000000000a2'"));
        Assert.Equal("1", await ScalarAsync("SELECT count(*) FROM sales.order_stage_events WHERE order_id = '00000000-0000-7000-8000-0000000000a2' AND at = '2026-02-15 09:00:00+00'"));
        Assert.Equal("0", await ScalarAsync("SELECT count(*) FROM messaging.outbound_messages"));
        Assert.False(db.Database.HasPendingModelChanges(), "Entities changed without a migration.");
    }
}
