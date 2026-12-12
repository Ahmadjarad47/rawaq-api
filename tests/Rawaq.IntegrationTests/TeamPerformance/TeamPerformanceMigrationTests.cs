using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.TeamPerformance;

/// <summary>S24.17: the TeamPerformance migration on a database that already has jobs gives each its first day (the day it is on) and starts both counters at 0; the model has no pending change.</summary>
[Collection(ApiCollection.Name)]
public sealed class TeamPerformanceMigrationTests(ApiFactory factory)
{
    private const string PreviousMigration = "20261212082642_Aftersales";

    [Fact]
    public async Task S24_17_the_migration_sets_first_job_date_to_job_date_for_every_job_and_the_counters_to_zero()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = "rawaq_team_performance_migration" }.ConnectionString;
        await factory.ExecuteAsync("DROP DATABASE IF EXISTS rawaq_team_performance_migration WITH (FORCE);");
        await factory.ExecuteAsync("CREATE DATABASE rawaq_team_performance_migration;");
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
            INSERT INTO operations.jobs (id, order_id, kind, team_id, job_date, time_window, status, address, completed_at, created_at) VALUES
              ('00000000-0000-7000-8000-0000000002a1', '00000000-0000-7000-8000-0000000000a1', 'installation', '00000000-0000-7000-8000-0000000000e1', '2026-03-10', 'am', 'done', 'site', '2026-03-10 09:00:00+00', now()),
              ('00000000-0000-7000-8000-0000000002a2', '00000000-0000-7000-8000-0000000000a2', 'installation', '00000000-0000-7000-8000-0000000000e1', '2026-03-12', 'pm', 'planned', 'site', NULL, now()),
              ('00000000-0000-7000-8000-0000000002a3', '00000000-0000-7000-8000-0000000000a3', 'delivery', '00000000-0000-7000-8000-0000000000e1', '2026-04-01', 'am', 'failed', 'site', NULL, now());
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

        Assert.Equal("3", await ScalarAsync("SELECT count(*) FROM operations.jobs"));
        Assert.Equal("3", await ScalarAsync("SELECT count(*) FROM operations.jobs WHERE first_job_date = job_date"));
        Assert.Equal("2026-03-10,2026-03-12,2026-04-01", await ScalarAsync("SELECT string_agg(first_job_date::text, ',' ORDER BY first_job_date) FROM operations.jobs"));
        Assert.Equal("3", await ScalarAsync("SELECT count(*) FROM operations.jobs WHERE reschedule_count = 0 AND fail_count = 0"));
        Assert.Equal("2", await ScalarAsync("SELECT count(*) FROM pg_indexes WHERE schemaname = 'operations' AND indexname IN ('ix_jobs_team_completed', 'ix_jobs_team_first_date')"));
        Assert.False(db.Database.HasPendingModelChanges(), "Entities changed without a migration.");
    }
}
