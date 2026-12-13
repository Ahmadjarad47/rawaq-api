using System.Diagnostics;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.TeamPerformance;

/// <summary>S24.18: the report over 50,000 jobs and a whole year answers in under 300 ms without the cache (one grouped statement over the indexes).</summary>
[Collection(ApiCollection.Name)]
public sealed class TeamPerformanceScaleTests(ApiFactory factory) : IAsyncLifetime
{
    private const string LiveIndex = "CREATE UNIQUE INDEX ux_jobs_live_per_order_kind ON operations.jobs (order_id, kind) WHERE status <> 'failed'";

    public Task InitializeAsync() => TeamPerformanceApi.ResetAsync(factory);

    public async Task DisposeAsync()
    {
        // The test dropped the one-live-job-per-order index to load many jobs; it comes back with an empty table.
        await factory.ExecuteAsync("DELETE FROM operations.jobs; DROP INDEX IF EXISTS operations.ux_jobs_live_per_order_kind; " + LiveIndex);
        await TeamPerformanceApi.ResetAsync(factory);
        await factory.ReseedOperationsAsync();
    }

    [Fact]
    public async Task S24_18_a_year_of_50000_jobs_is_reported_in_under_300_ms_without_the_cache()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await factory.ExecuteAsync("DROP INDEX operations.ux_jobs_live_per_order_kind");
        await factory.ExecuteAsync(
            """
            INSERT INTO operations.jobs (id, order_id, kind, team_id, job_date, first_job_date, time_window, status, address, completed_at, reschedule_count, fail_count, created_at)
            SELECT gen_random_uuid(), (SELECT id FROM sales.orders LIMIT 1), t.kind, t.id, d::date, d::date, 'am', 'done', 'x', d + interval '10 hours', 0, 0, now()
            FROM generate_series('2026-01-01'::date, '2026-12-31'::date, interval '1 day') d
            CROSS JOIN (SELECT id, kind FROM operations.teams ORDER BY name LIMIT 4) t
            CROSS JOIN generate_series(1, 35) n
            """);
        await factory.ExecuteAsync("ANALYZE operations.jobs");
        Assert.True(await factory.CountAsync("SELECT count(*) FROM operations.jobs") >= 50_000);
        await TeamPerformanceApi.EvictAsync(factory);

        // A first call warms the code paths; the measured one has its own cache key (another kind), so it reads the table.
        var warm = await TeamPerformanceApi.ReportAsync(owner, "2026-01-01", "2026-12-31", "installation");
        var clock = Stopwatch.StartNew();
        var report = await TeamPerformanceApi.ReportAsync(owner, "2026-01-01", "2026-12-31", "delivery");
        clock.Stop();

        Assert.True(clock.ElapsedMilliseconds < 300, $"The report took {clock.ElapsedMilliseconds} ms.");
        Assert.Equal(365 * 35 * 2, report.GetProperty("totals").GetProperty("all").GetProperty("jobsDone").GetInt32());
        Assert.Equal(100.0m, report.GetProperty("totals").GetProperty("all").GetProperty("onTimePct").GetDecimal());
        Assert.True(warm.GetProperty("totals").GetProperty("all").GetProperty("jobsDone").GetInt32() > 0);
    }
}
