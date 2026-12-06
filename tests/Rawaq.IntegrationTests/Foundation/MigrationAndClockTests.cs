using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Rawaq.Infrastructure.Persistence;
using Rawaq.Infrastructure.Time;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Foundation;

/// <summary>The foundation migration applies to an empty database and matches the model; IClock gives the Kuwait business date.</summary>
[Collection(ApiCollection.Name)]
public sealed class MigrationAndClockTests(ApiFactory factory)
{
    [Fact]
    public async Task The_foundation_migration_applies_to_an_empty_database_and_creates_the_tables_and_extension()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(factory.EmptyDatabaseConnectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new ApplicationDbContext(options);

        await db.Database.MigrateAsync();

        Assert.False(db.Database.HasPendingModelChanges(), "Entities changed without a migration.");
        await using var connection = new NpgsqlConnection(factory.EmptyDatabaseConnectionString);
        await connection.OpenAsync();
        foreach (var table in new[]
        {
            "public.audit_log", "outbox.messages", "numbering.counters",
            "identity.roles", "identity.role_permissions", "identity.users", "identity.user_permission_overrides", "identity.sessions", "identity.refresh_tokens",
        })
        {
            await using var command = new NpgsqlCommand($"SELECT to_regclass('{table}') IS NOT NULL", connection);
            Assert.True((bool)(await command.ExecuteScalarAsync())!, $"{table} is missing.");
        }

        await using var extension = new NpgsqlCommand("SELECT count(*) FROM pg_extension WHERE extname = 'pg_trgm'", connection);
        Assert.Equal(1L, await extension.ExecuteScalarAsync());
    }

    [Theory]
    [InlineData("2026-12-06T10:00:00Z", "2026-12-06")]
    [InlineData("2026-12-06T20:59:59Z", "2026-12-06")]
    [InlineData("2026-12-06T21:00:00Z", "2026-12-07")]
    [InlineData("2026-12-31T22:00:00Z", "2027-01-01")]
    public void Today_is_the_date_in_Kuwait_and_UtcNow_has_offset_zero(string utc, string expectedToday)
    {
        var provider = new FakeTimeProvider(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture));
        var clock = new SystemClock(provider);

        Assert.Equal(DateOnly.Parse(expectedToday, System.Globalization.CultureInfo.InvariantCulture), clock.Today);
        Assert.Equal(TimeSpan.Zero, clock.UtcNow.Offset);
    }
}
