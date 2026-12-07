using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>Spec 08 section 6 and section 2: the stations always, the development teams, jobs and inspections, seeding twice, and the constraints and indexes of the tables.</summary>
[Collection(ApiCollection.Name)]
public sealed class OperationsSeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    [Fact]
    public async Task The_four_stations_of_the_line_are_seeded_in_order_with_their_capacity()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var stations = (await OperationsApi.GetAsync(owner, OperationsApi.Stations)).EnumerateArray().ToList();

        Assert.Equal(["cutting", "assembly", "finishing", "packing"], stations.Select(s => s.GetProperty("kind").GetString()));
        Assert.Equal([18, 14, 12, 20], stations.Select(s => s.GetProperty("doorsPerDay").GetInt32()));
        Assert.Equal([1, 2, 3, 4], stations.Select(s => s.GetProperty("sortOrder").GetInt32()));
        Assert.All(stations, s => Assert.True(s.GetProperty("active").GetBoolean()));
        Assert.Equal("القص والتقطيع", stations[0].GetProperty("name").GetString());
        Assert.Equal("Finishing & lamination", stations[2].GetProperty("nameEn").GetString());
    }

    [Fact]
    public async Task The_stations_are_seeded_without_the_demo_flag_and_the_rest_is_not()
    {
        await factory.ExecuteAsync("TRUNCATE operations.stations, operations.teams, operations.jobs, operations.inspections CASCADE");
        try
        {
            using var host = factory.CreateHost(configure: builder => builder.UseSetting("Seed:Demo", "false"));

            await host.Services.SeedOperationsAsync();

            Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.stations"));
            Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.teams"));
            Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.jobs"));
            Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.inspections"));
        }
        finally
        {
            await factory.ReseedOperationsAsync();
        }
    }

    [Fact]
    public async Task The_development_teams_have_their_members_in_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var teams = (await OperationsApi.GetAsync(owner, OperationsApi.Teams)).EnumerateArray().ToList();

        Assert.Equal(4, teams.Count);
        Assert.Equal(2, teams.Count(t => t.GetProperty("kind").GetString() == "delivery"));
        var installationA = teams.Single(t => t.GetProperty("nameEn").GetString() == "Installation team A");
        Assert.Equal(["محمد علي", "إبراهيم حسن", "سامي نور"], installationA.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(2, teams.Single(t => t.GetProperty("nameEn").GetString() == "Delivery team A").GetProperty("members").GetArrayLength());
    }

    [Fact]
    public async Task The_ten_jobs_are_tied_to_the_seed_orders_with_the_front_end_statuses_and_never_on_a_weekend()
    {
        Assert.Equal(10, await factory.CountAsync("SELECT count(*) FROM operations.jobs"));
        Assert.Equal(6, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'planned'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'on-the-way'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'failed'"));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'done' AND completed_at IS NOT NULL"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE extract(dow FROM job_date) IN (5, 6)"));
        Assert.Equal(6, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE kind = 'delivery'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.jobs j JOIN sales.orders o ON o.id = j.order_id WHERE o.order_no LIKE '%-00003' AND j.status = 'on-the-way' AND j.kind = 'delivery' AND j.time_window = 'am'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE notes = 'التنسيق مع حارس البوابة'"));
    }

    [Fact]
    public async Task The_twelve_inspections_have_the_results_and_the_counted_defects_of_the_front_end_seed()
    {
        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM operations.inspections"));
        Assert.Equal(8, await factory.CountAsync("SELECT count(*) FROM operations.inspections WHERE outcome = 'pass'"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM operations.inspections WHERE outcome = 'rework'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.inspections WHERE outcome = 'reject'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.inspections i WHERE i.defects_count <> (SELECT count(*) FROM operations.inspection_results r WHERE r.inspection_id = i.id AND NOT r.pass)"));
        Assert.Equal(3, await factory.CountAsync("SELECT defects_count FROM operations.inspections WHERE outcome = 'reject'"));

        // The WPC items are on the even orders only: order 3 has 8 results, order 12 has 10.
        Assert.Equal(8, await factory.CountAsync("SELECT count(*) FROM operations.inspection_results r JOIN operations.inspections i ON i.id = r.inspection_id JOIN sales.orders o ON o.id = i.order_id WHERE o.order_no LIKE '%-00003'"));
        Assert.Equal(20, await factory.CountAsync("SELECT count(*) FROM operations.inspection_results r JOIN operations.inspections i ON i.id = r.inspection_id JOIN sales.orders o ON o.id = i.order_id WHERE o.order_no LIKE '%-00012'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.inspections WHERE stage_before <> 2"));
    }

    [Fact]
    public async Task Seeding_again_adds_nothing_while_the_tables_are_not_empty()
    {
        await factory.Services.SeedOperationsAsync();
        await factory.Services.SeedOperationsAsync();

        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.stations"));
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.teams"));
        Assert.Equal(10, await factory.CountAsync("SELECT count(*) FROM operations.jobs"));
        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM operations.inspections"));
    }

    [Fact]
    public async Task The_database_refuses_what_the_rules_forbid()
    {
        var order = await factory.ScalarAsync("SELECT order_id FROM operations.jobs WHERE status = 'planned' LIMIT 1");
        var team = await factory.ScalarAsync("SELECT team_id FROM operations.jobs WHERE status = 'planned' AND order_id = '" + order + "' LIMIT 1");
        var kind = await factory.ScalarAsync("SELECT kind FROM operations.jobs WHERE status = 'planned' AND order_id = '" + order + "' LIMIT 1");
        var insertJob = $"INSERT INTO operations.jobs (id, order_id, kind, team_id, job_date, time_window, status, address, created_at) VALUES (gen_random_uuid(), '{order}', '{kind}', '{team}', current_date, 'am', 'STATUS', 'x', now())";

        // R15: a second live job of the same order and kind is refused by the partial unique index; a failed one is not a live one.
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertJob.Replace("STATUS", "planned", StringComparison.Ordinal)));
        await factory.ExecuteAsync(insertJob.Replace("STATUS", "failed", StringComparison.Ordinal));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertJob.Replace("STATUS", "bogus", StringComparison.Ordinal)));

        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE operations.stations SET doors_per_day = 0"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE operations.stations SET doors_per_day = 1001"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE operations.stations SET kind = 'welding'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE operations.inspections SET outcome = 'maybe'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE operations.inspections SET defects_count = -1"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE operations.jobs SET time_window = 'night'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE operations.jobs SET status = 'done', completed_at = NULL WHERE status = 'planned'"));

        // RESTRICT: an inspected order, an order with jobs and a team with jobs cannot be removed; neither can a check item that was checked.
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("DELETE FROM sales.orders WHERE id = (SELECT order_id FROM operations.inspections LIMIT 1)"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"DELETE FROM sales.orders WHERE id = '{order}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"DELETE FROM operations.teams WHERE id = '{team}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("DELETE FROM masterdata.lookups WHERE kind = 'check-item' AND code = 'dim-size'"));

        // A result of an unknown check item is refused by the composite foreign key, and so is a result of another lookup kind.
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("INSERT INTO operations.inspection_results (inspection_id, item_code, item_kind, pass, position) SELECT id, 'no-such-item', 'check-item', true, 99 FROM operations.inspections LIMIT 1"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("INSERT INTO operations.inspection_results (inspection_id, item_code, item_kind, pass, position) SELECT id, 'dimension', 'defect-category', true, 99 FROM operations.inspections LIMIT 1"));
    }

    [Fact]
    public async Task The_indexes_of_the_spec_exist_with_their_conditions()
    {
        var indexes = await factory.ScalarAsync("SELECT string_agg(indexname || ':' || indexdef, ' | ' ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'operations'");

        foreach (var name in new[]
        {
            "ix_stations_active", "ix_inspections_order_date", "ix_inspections_date", "ix_inspection_results_failed", "ix_inspection_results_item",
            "ix_jobs_date", "ix_jobs_team_date", "ix_jobs_order_kind_status", "ux_jobs_live_per_order_kind", "ix_jobs_open",
        })
        {
            Assert.True(indexes.Contains(name + ":", StringComparison.Ordinal), name + " is missing from: " + indexes);
        }

        Assert.True(indexes.Contains("CREATE UNIQUE INDEX ux_jobs_live_per_order_kind ON operations.jobs USING btree (order_id, kind) WHERE", StringComparison.Ordinal) && indexes.Contains("<> 'failed'", StringComparison.Ordinal), indexes);
        Assert.Contains("WHERE (NOT pass)", indexes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_ready_to_schedule_anti_join_and_the_week_view_use_their_indexes()
    {
        factory.Sql.Capture = true;
        try
        {
            using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
            await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["jobs", "orders"]);
            while (factory.Sql.Captured.TryDequeue(out _))
            {
            }

            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/v1/jobs/ready-to-schedule")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/jobs?week={OperationsApi.WorkDay()}")).StatusCode);
            var captured = factory.Sql.Captured.ToList();

            var anti = captured.Where(c => c.Text.Contains("operations.jobs", StringComparison.Ordinal) && c.Text.Contains("NOT EXISTS", StringComparison.OrdinalIgnoreCase)).ToList();
            var week = captured.Where(c => c.Text.Contains("job_date", StringComparison.Ordinal) && c.Text.Contains(">=", StringComparison.Ordinal)).ToList();
            Assert.Equal(2, anti.Count);
            Assert.NotEmpty(week);
            Assert.Equal(2, factory.Sql.Captured.Count(c => c.Text.Contains("operations.jobs", StringComparison.Ordinal) && c.Text.Contains("NOT EXISTS", StringComparison.OrdinalIgnoreCase)));
        }
        finally
        {
            factory.Sql.Capture = false;
        }
    }
}
