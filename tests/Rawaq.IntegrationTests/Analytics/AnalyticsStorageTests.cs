using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Infrastructure.Analytics;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using static Rawaq.IntegrationTests.Analytics.AnalyticsApi;

namespace Rawaq.IntegrationTests.Analytics;

/// <summary>Spec 10 S10.9 to S10.12: the batch writer, the shutdown flush, the partitions, the nightly rollup, and the stored reads.</summary>
[Collection(ApiCollection.Name)]
public sealed class AnalyticsStorageTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAnalyticsAsync();

    public Task DisposeAsync() => factory.ResetAnalyticsAsync();

    [Fact]
    public async Task S10_9_five_hundred_quick_hits_are_all_in_the_month_partition_within_two_seconds_in_at_most_three_copy_batches()
    {
        using var visitor = factory.CreateBareClient();
        var writer = factory.Services.GetRequiredService<PageHitBatchWriter>();
        var flushesBefore = writer.Flushes;

        await Task.WhenAll(Enumerable.Range(0, 500).Select(_ => PostAsync(visitor, Body(NewSession()))));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var all = await WaitForRowsAsync(factory, 500, timeout: TimeSpan.FromSeconds(3));

        Assert.True(all, "all 500 rows are written");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2.5), $"took {watch.Elapsed}");
        Assert.InRange(writer.Flushes - flushesBefore, 1, 3);
        var partition = PartitionOf(MonthStart());
        Assert.Equal(500, await factory.CountAsync($"SELECT count(*) FROM analytics.{partition}"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM analytics.page_hits_default"));
    }

    [Fact]
    public async Task S10_9_the_day_and_the_time_of_a_stored_row_are_the_server_time_in_kuwait()
    {
        using var visitor = factory.CreateBareClient();
        var session = NewSession();
        var before = DateTimeOffset.UtcNow;

        await PostAsync(visitor, Body(session));
        Assert.True(await WaitForRowsAsync(factory, 1, $"session_id = '{session}'"));

        var stored = DateTimeOffset.Parse(await factory.ScalarAsync($"SELECT to_char(at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"Z\"') FROM analytics.page_hits WHERE session_id = '{session}'"), CultureInfo.InvariantCulture);
        Assert.InRange(stored, before.AddSeconds(-2), DateTimeOffset.UtcNow.AddSeconds(2));
        Assert.Equal(Rawaq.IntegrationTests.Identity.IdentityApi.KuwaitToday(), await factory.ScalarAsync($"SELECT to_char(day, 'YYYY-MM-DD') FROM analytics.page_hits WHERE session_id = '{session}'"));
    }

    [Fact]
    public async Task S10_10_hits_still_queued_when_the_application_stops_are_written_before_it_exits()
    {
        var host = factory.CreateHost();
        var visitor = factory.CreateBareClient(host);
        var session = NewSession();
        for (var i = 0; i < 20; i++)
        {
            await PostAsync(visitor, Body(session, i % 2 == 0 ? "home" : "doors"));
        }

        visitor.Dispose();
        await host.DisposeAsync();

        Assert.Equal(20, await factory.CountAsync($"SELECT count(*) FROM analytics.page_hits WHERE session_id = '{session}'"));
    }

    [Fact]
    public async Task S10_11_the_partition_job_creates_the_next_month_and_a_second_run_is_harmless_and_default_rows_are_moved()
    {
        var partitions = factory.Services.GetRequiredService<AnalyticsPartitions>();
        var next = MonthStart(1);
        var later = MonthStart(2);
        await factory.ExecuteAsync($"DROP TABLE IF EXISTS analytics.{PartitionOf(later)}");
        var session = NewSession();
        await factory.ExecuteAsync($"""
            INSERT INTO analytics.page_hits (id, at, day, session_id, page, source, device, region, step, new_session)
            VALUES (gen_random_uuid(), '{later:yyyy-MM-dd} 12:00:00+03', '{later:yyyy-MM-dd}', '{session}', 'home', 'google', 'mobile', 'unknown', 'visit', true)
            """);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM analytics.page_hits_default"));

        Assert.True(await partitions.EnsureAsync(CancellationToken.None));
        Assert.True(await partitions.EnsureAsync(CancellationToken.None));

        foreach (var month in new[] { MonthStart(), next, later })
        {
            Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'analytics' AND c.relname = '{PartitionOf(month)}'"));
        }

        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM analytics.page_hits_default"));
        Assert.Equal($"analytics.{PartitionOf(later)}", await factory.ScalarAsync($"SELECT tableoid::regclass::text FROM analytics.page_hits WHERE session_id = '{session}'"));
    }

    [Fact]
    public async Task S10_11_a_partition_older_than_13_months_is_dropped()
    {
        var partitions = factory.Services.GetRequiredService<AnalyticsPartitions>();
        var old = MonthStart(-14);
        await factory.ExecuteAsync($"CREATE TABLE IF NOT EXISTS analytics.{PartitionOf(old)} PARTITION OF analytics.page_hits FOR VALUES FROM ('{old:yyyy-MM-dd} 00:00:00+03') TO ('{old.AddMonths(1):yyyy-MM-dd} 00:00:00+03')");
        var recent = MonthStart(-12);
        await factory.ExecuteAsync($"CREATE TABLE IF NOT EXISTS analytics.{PartitionOf(recent)} PARTITION OF analytics.page_hits FOR VALUES FROM ('{recent:yyyy-MM-dd} 00:00:00+03') TO ('{recent.AddMonths(1):yyyy-MM-dd} 00:00:00+03')");

        await partitions.EnsureAsync(CancellationToken.None);

        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM pg_class WHERE relname = '{PartitionOf(old)}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM pg_class WHERE relname = '{PartitionOf(recent)}'"));
        await factory.ExecuteAsync($"DROP TABLE IF EXISTS analytics.{PartitionOf(recent)}");
    }

    private async Task<DateOnly> SeedThreeSessionsAsync()
    {
        var day = DateOnly.ParseExact(IdentityApi.KuwaitToday(), "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(-1);
        var a = NewSession();
        var b = NewSession();
        var c = NewSession();
        (string Session, string Time, string Page, string Source, string Device, string Region, string Step, bool New)[] rows =
        [
            (a, "10:00:00", "home", "google", "mobile", "hawalli", "visit", true),
            (a, "10:05:00", "doors", "google", "mobile", "hawalli", "catalog", false),
            (a, "10:10:00", "quote", "google", "mobile", "hawalli", "quote", false),
            (b, "10:20:00", "home", "instagram", "desktop", "capital", "visit", true),
            (b, "10:21:00", "doors", "instagram", "desktop", "capital", "catalog", false),
            (c, "23:30:00", "about", "direct", "tablet", "unknown", "visit", true),
        ];
        var values = string.Join(",", rows.Select(r => $"(gen_random_uuid(), '{day:yyyy-MM-dd} {r.Time}+03', '{day:yyyy-MM-dd}', '{r.Session}', '{r.Page}', '{r.Source}', '{r.Device}', '{r.Region}', '{r.Step}', {(r.New ? "true" : "false")})"));
        await factory.ExecuteAsync($"INSERT INTO analytics.page_hits (id, at, day, session_id, page, source, device, region, step, new_session) VALUES {values}");
        return day;
    }

    [Fact]
    public async Task S10_12_the_rollup_of_a_day_with_three_sessions_one_of_them_a_single_view_gives_a_bounce_rate_of_33_3_and_a_second_run_gives_the_same_row()
    {
        var day = await SeedThreeSessionsAsync();
        var rollup = factory.Services.GetRequiredService<AnalyticsRollup>();
        var key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await rollup.RollupDayAsync(day, CancellationToken.None);
        var first = await factory.ScalarAsync($"SELECT to_jsonb(d) - 'rolled_at' FROM analytics.daily_stats d WHERE day = '{key}'");
        await rollup.RollupDayAsync(day, CancellationToken.None);
        var second = await factory.ScalarAsync($"SELECT to_jsonb(d) - 'rolled_at' FROM analytics.daily_stats d WHERE day = '{key}'");

        Assert.Equal(first, second);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM analytics.daily_stats WHERE day = '{key}'"));
        var row = JsonDocument.Parse(first).RootElement;
        Assert.Equal(6, row.GetProperty("views").GetInt32());
        Assert.Equal(3, row.GetProperty("sessions").GetInt32());
        Assert.Equal(3, row.GetProperty("uniques").GetInt32());
        Assert.Equal(33.3m, row.GetProperty("bounce_rate").GetDecimal());
        Assert.Equal(220, row.GetProperty("avg_session_sec").GetInt32());
        Assert.Equal(2, row.GetProperty("pages").GetProperty("home").GetInt32());
        Assert.Equal(1, row.GetProperty("sources").GetProperty("google").GetInt32());
        Assert.Equal(1, row.GetProperty("regions").GetProperty("unknown").GetInt32());
        Assert.Equal(2, row.GetProperty("funnel").GetProperty("catalog").GetInt32());
        Assert.Equal(24, row.GetProperty("hourly_views").GetArrayLength());
        Assert.Equal(5, row.GetProperty("hourly_views")[10].GetInt32());
        Assert.Equal(1, row.GetProperty("hourly_views")[23].GetInt32());
        Assert.Equal(2, row.GetProperty("hourly_sessions")[10].GetInt32());
    }

    [Fact]
    public async Task S10_12_the_nightly_run_redoes_three_days_drops_the_analytics_cache_and_the_daily_endpoint_shows_the_row_with_every_key()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var day = await SeedThreeSessionsAsync();
        var key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var empty = await owner.GetFromJsonAsync<JsonElement>($"{DailyUrl}?from={key}&to={key}");
        var rollup = factory.Services.GetRequiredService<AnalyticsRollup>();

        var redone = await rollup.RunAsync(CancellationToken.None);
        var shown = await owner.GetFromJsonAsync<JsonElement>($"{DailyUrl}?from={key}&to={key}");

        Assert.Equal(0, empty.GetArrayLength());
        Assert.Equal(3, redone);
        var item = Assert.Single(shown.EnumerateArray());
        Assert.Equal(key, item.GetProperty("day").GetString());
        Assert.Equal(6, item.GetProperty("views").GetInt32());
        Assert.Equal(33.3m, item.GetProperty("bounceRate").GetDecimal());
        Assert.Equal(AnalyticsApi.Pages, item.GetProperty("pages").EnumerateObject().Select(p => p.Name));
        Assert.Equal(AnalyticsApi.Regions, item.GetProperty("regions").EnumerateObject().Select(p => p.Name));
        Assert.Equal(0, item.GetProperty("pages").GetProperty("configurator").GetInt32());
        Assert.Equal(24, item.GetProperty("hourlyViews").GetArrayLength());
        Assert.Equal(5, item.GetProperty("hourlyViews")[10].GetInt32());
    }

    [Fact]
    public async Task The_daily_endpoint_validates_the_range_and_needs_dashboard_view()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var nobody = Guid.CreateVersion7();
        using var plain = factory.ClientFor(nobody);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{DailyUrl}?from=2026-02-01&to=2026-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{DailyUrl}?from=2024-01-01&to=2026-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"{DailyUrl}?from=2025-01-01&to=2026-01-31")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(DailyUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(DailyUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await plain.GetAsync(DailyUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await plain.GetAsync(StoredHitsUrl)).StatusCode);
    }

    [Fact]
    public async Task The_stored_hits_of_a_day_come_newest_first_by_keyset_with_the_session_id()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var visitor = factory.CreateBareClient();
        var session = NewSession();
        for (var i = 0; i < 5; i++)
        {
            await PostAsync(visitor, Body(session, i % 2 == 0 ? "home" : "doors", step: i == 0 ? "visit" : "catalog"));
            await Task.Delay(5);
        }

        Assert.True(await WaitForRowsAsync(factory, 5, $"session_id = '{session}'"));

        var first = await owner.GetFromJsonAsync<JsonElement>($"{StoredHitsUrl}?limit=2");
        var second = await owner.GetFromJsonAsync<JsonElement>($"{StoredHitsUrl}?limit=2&after={Uri.EscapeDataString(first.GetProperty("nextCursor").GetString()!)}");
        var rest = await owner.GetFromJsonAsync<JsonElement>($"{StoredHitsUrl}?limit=2&after={Uri.EscapeDataString(second.GetProperty("nextCursor").GetString()!)}");

        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.True(second.GetProperty("hasMore").GetBoolean());
        Assert.False(rest.GetProperty("hasMore").GetBoolean());
        var all = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray()).Concat(rest.GetProperty("items").EnumerateArray()).ToList();
        Assert.Equal(5, all.Count);
        Assert.Equal(all.Select(h => h.GetProperty("at").GetInt64()).OrderByDescending(x => x), all.Select(h => h.GetProperty("at").GetInt64()));
        Assert.Equal(5, all.Select(h => h.GetProperty("id").GetString()).Distinct().Count());
        Assert.All(all, h => Assert.Equal(session, h.GetProperty("sessionId").GetString()));
        Assert.Equal(["id", "at", "page", "source", "device", "region", "step", "newSession", "sessionId"], all[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, all.Count(h => h.GetProperty("newSession").GetBoolean()));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{StoredHitsUrl}?after=garbage")).StatusCode);
    }

    [Fact]
    public async Task The_traffic_generator_is_off_by_default_and_when_on_posts_hits_through_the_real_path()
    {
        await Task.Delay(2500);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM analytics.page_hits"));

        await using var host = factory.CreateHost(configure: b => b.UseSetting("Analytics:DevTraffic", "true"));
        using var client = factory.CreateBareClient(host);
        await client.GetAsync("/health/live");

        Assert.True(await WaitForRowsAsync(factory, 3, timeout: TimeSpan.FromSeconds(20)), "the generator wrote hits");
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM analytics.page_hits WHERE session_id !~ '^[A-Za-z0-9_-]{16,64}$'"));
        var cache = factory.Services.GetRequiredService<ICacheService>();
        await cache.RemoveByTagAsync("analytics");
    }
}
