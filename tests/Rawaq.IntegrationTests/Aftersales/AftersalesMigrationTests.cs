using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>S19.21: the Aftersales migration on a database that already has orders at the Installed stage gives each of them its door units (one per door), with the install day, team, warranty and token.</summary>
[Collection(ApiCollection.Name)]
public sealed class AftersalesMigrationTests(ApiFactory factory)
{
    private const string PreviousMigration = "20261211161809_ContractProjects";

    [Fact]
    public async Task S19_21_the_migration_makes_the_units_of_every_installed_order_and_none_for_the_others()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = "rawaq_aftersales_migration" }.ConnectionString;
        await factory.ExecuteAsync("DROP DATABASE IF EXISTS rawaq_aftersales_migration WITH (FORCE);");
        await factory.ExecuteAsync("CREATE DATABASE rawaq_aftersales_migration;");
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
            INSERT INTO operations.teams (id, name, kind, active, created_at) VALUES ('00000000-0000-7000-8000-0000000000e1', 'فريق التركيب', 'installation', true, now());
            INSERT INTO catalog.products (id, slug, type, family, name, name_en, width, height, price, active, created_at)
            VALUES ('00000000-0000-7000-8000-0000000000d1', 'p1', 'PVC', 'plain', 'باب سادة', 'Plain door', 90, 210, 50, true, now()),
                   ('00000000-0000-7000-8000-0000000000d2', 'p2', 'WPC', 'modern', 'باب حديث', 'Modern door', 90, 210, 80, true, now());
            INSERT INTO sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, total, paid, door_count, stage_changed_at, created_at) VALUES
              ('00000000-0000-7000-8000-0000000000a1', 'ORD-2026-00001', '00000000-0000-7000-8000-0000000000c1', 'site', 'completed', 5, '2026-02-01', '2026-02-20', 100, 0, 5, '2026-03-10 22:30:00+00', now()),
              ('00000000-0000-7000-8000-0000000000a2', 'ORD-2026-00002', '00000000-0000-7000-8000-0000000000c1', 'site', 'in-progress', 3, '2026-02-01', '2026-02-20', 100, 0, 2, now(), now()),
              ('00000000-0000-7000-8000-0000000000a3', 'ORD-2026-00003', '00000000-0000-7000-8000-0000000000c1', 'site', 'cancelled', 5, '2026-02-01', '2026-02-20', 100, 0, 1, '2026-04-01 09:00:00+00', now());
            INSERT INTO sales.order_items (id, order_id, line_no, product_id, color, width, height, qty, unit_price) VALUES
              ('00000000-0000-7000-8000-0000000001a1', '00000000-0000-7000-8000-0000000000a1', 1, '00000000-0000-7000-8000-0000000000d1', 'white', 90, 210, 2, 20),
              ('00000000-0000-7000-8000-0000000001a2', '00000000-0000-7000-8000-0000000000a1', 2, '00000000-0000-7000-8000-0000000000d2', 'black', 100, 220, 3, 20),
              ('00000000-0000-7000-8000-0000000001a3', '00000000-0000-7000-8000-0000000000a2', 1, '00000000-0000-7000-8000-0000000000d1', 'white', 90, 210, 2, 50),
              ('00000000-0000-7000-8000-0000000001a4', '00000000-0000-7000-8000-0000000000a3', 1, '00000000-0000-7000-8000-0000000000d1', NULL, NULL, NULL, 1, 100);
            INSERT INTO operations.jobs (id, order_id, kind, team_id, job_date, time_window, status, address, completed_at, created_at)
            VALUES ('00000000-0000-7000-8000-0000000002a1', '00000000-0000-7000-8000-0000000000a1', 'installation', '00000000-0000-7000-8000-0000000000e1', '2026-03-10', 'am', 'done', 'site', '2026-03-10 09:00:00+00', now());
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

        // Five units for the installed order (2 + 3), one for the cancelled one that had reached stage 5 (R4: units are never taken back), none for the order at stage 3.
        Assert.Equal("5", await ScalarAsync("SELECT count(*) FROM aftersales.door_units WHERE order_id = '00000000-0000-7000-8000-0000000000a1'"));
        Assert.Equal("1", await ScalarAsync("SELECT count(*) FROM aftersales.door_units WHERE order_id = '00000000-0000-7000-8000-0000000000a3'"));
        Assert.Equal("0", await ScalarAsync("SELECT count(*) FROM aftersales.door_units WHERE order_id = '00000000-0000-7000-8000-0000000000a2'"));
        Assert.Equal("ORD-2026-00001-1-1,ORD-2026-00001-1-2,ORD-2026-00001-2-1,ORD-2026-00001-2-2,ORD-2026-00001-2-3",
            await ScalarAsync("SELECT string_agg(code, ',' ORDER BY code) FROM aftersales.door_units WHERE order_id = '00000000-0000-7000-8000-0000000000a1'"));
        Assert.Equal("6", await ScalarAsync("SELECT count(DISTINCT public_token) FROM aftersales.door_units"));

        // The install day is the Kuwait day of stage_changed_at (22:30 UTC is already the next day in Kuwait), the team that of the done job, the warranty and the first maintenance 12 months.
        Assert.Equal("2026-03-11", await ScalarAsync("SELECT min(installed_on)::text FROM aftersales.door_units WHERE order_id = '00000000-0000-7000-8000-0000000000a1'"));
        Assert.Equal("5", await ScalarAsync("SELECT count(*) FROM aftersales.door_units WHERE installed_by_team_id = '00000000-0000-7000-8000-0000000000e1'"));
        Assert.Equal("5", await ScalarAsync("SELECT count(*) FROM aftersales.door_units WHERE warranty_months = 12 AND warranty_ends_on = '2027-03-11' AND next_maintenance_on = '2027-03-11' AND maintenance_cycles = 0 AND active"));
        Assert.Equal("white", await ScalarAsync("SELECT color FROM aftersales.door_units WHERE code = 'ORD-2026-00001-1-1'"));
        Assert.Equal("Modern door", await ScalarAsync("SELECT product_name_en FROM aftersales.door_units WHERE code = 'ORD-2026-00001-2-3'"));
        Assert.False(db.Database.HasPendingModelChanges(), "Entities changed without a migration.");
    }
}
