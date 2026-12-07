using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Common.Pagination;
using Rawaq.Infrastructure.Crm;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Crm;

/// <summary>S4.11 to S4.13: the server-written activity log, its cursor paging, retention and event.</summary>
[Collection(ApiCollection.Name)]
public sealed class ActivityTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetCrmAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static string CursorOf(JsonElement item) => Cursor.Encode(item.GetProperty("at").GetDateTimeOffset(), item.GetProperty("id").GetGuid());

    [Fact]
    public async Task S4_11_a_command_that_writes_an_activity_and_then_fails_leaves_no_line_and_no_event()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await factory.ExecuteAsync("TRUNCATE outbox.messages;");

        var failed = await owner.PostAsync("/api/v1/probe/activity-fail", null);

        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM crm.activities"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE ref = 'ORD-2026-99999'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
    }

    [Fact]
    public async Task A_committed_activity_has_the_actor_the_texts_the_subject_and_gives_an_event_to_dashboard_viewers_only()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        var otherId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "dashboard.view");
        factory.Permissions.Grant(otherId, "customers.view");
        using var viewer = factory.ClientFor(viewerId);
        using var other = factory.ClientFor(otherId);
        await using var viewerStream = await SseClient.ConnectAsync(viewer);
        await using var otherStream = await SseClient.ConnectAsync(other);

        var ok = await owner.PostAsync("/api/v1/probe/activity-ok", null);
        await factory.DrainOutboxAsync();
        var seen = await viewerStream.NextOfTypeAsync("change");
        var first = (await CrmApi.ActivitiesAsync(viewer, "limit=1")).GetProperty("items")[0];
        var one = await viewer.GetAsync($"/api/v1/activities/{first.GetProperty("id").GetGuid()}");

        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal("activities", seen.Json.GetProperty("topic").GetString());
        Assert.Equal("created", seen.Json.GetProperty("action").GetString());
        Assert.Equal("payment", first.GetProperty("kind").GetString());
        Assert.Equal("دفعة جديدة 12.500 د.ك على ORD-2026-99998", first.GetProperty("text").GetString());
        Assert.Equal("New payment 12.500 KWD on ORD-2026-99998", first.GetProperty("textEn").GetString());
        Assert.Equal("ORD-2026-99998", first.GetProperty("ref").GetString());
        Assert.Equal("orders", first.GetProperty("topic").GetString());
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE ref = 'ORD-2026-99998' AND actor_id IS NOT NULL"));
        await Assert.ThrowsAsync<TimeoutException>(() => otherStream.NextOfTypeAsync("change", TimeSpan.FromMilliseconds(800)));
    }

    [Fact]
    public async Task S4_12_pages_by_cursor_have_no_repeats_or_gaps_and_since_returns_only_the_new_lines()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var first = await CrmApi.ActivitiesAsync(owner, "limit=2");
        var second = await CrmApi.ActivitiesAsync(owner, $"limit=2&after={first.GetProperty("nextCursor").GetString()}");
        var ids = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("id").GetGuid()).ToList();

        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.False(second.GetProperty("hasMore").GetBoolean());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("nextCursor").ValueKind);
        Assert.Equal(4, ids.Distinct().Count());
        var times = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("at").GetDateTimeOffset()).ToList();
        Assert.Equal([.. times.OrderByDescending(t => t)], times);

        var newest = CursorOf(first.GetProperty("items")[0]);
        Assert.Empty((await CrmApi.ActivitiesAsync(owner, $"since={newest}")).GetProperty("items").EnumerateArray());
        await owner.PostAsync("/api/v1/probe/activity-ok", null);
        var fresh = await CrmApi.ActivitiesAsync(owner, $"since={newest}");

        Assert.Single(fresh.GetProperty("items").EnumerateArray());
        Assert.Equal("ORD-2026-99998", fresh.GetProperty("items")[0].GetProperty("ref").GetString());
        Assert.Equal(JsonValueKind.Null, fresh.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task The_kind_filter_a_bad_cursor_and_a_missing_line_are_handled()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var stock = await CrmApi.ActivitiesAsync(owner, "kind=stock");
        var bad = await owner.GetAsync("/api/v1/activities?after=not-a-cursor");
        var badSince = await owner.GetAsync("/api/v1/activities?since=!!");
        var missing = await owner.GetAsync($"/api/v1/activities/{Guid.NewGuid()}");

        Assert.Single(stock.GetProperty("items").EnumerateArray());
        Assert.Equal("stock", stock.GetProperty("items")[0].GetProperty("kind").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Paging.InvalidCursor", await IdentityApi.CodeAsync(bad));
        Assert.Equal(HttpStatusCode.BadRequest, badSince.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task S4_13_the_retention_job_deletes_old_lines_in_batches_keeps_new_ones_and_drops_the_cache_tag()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await factory.ExecuteAsync("""
            INSERT INTO crm.activities (id, at, kind, text)
            SELECT gen_random_uuid(), now() - interval '40 days' - (g || ' seconds')::interval, 'order', 'قديم ' || g
            FROM generate_series(1, 12000) g;
            """);
        var before = await CrmApi.ActivitiesAsync(owner, "limit=100");
        Assert.Equal(100, before.GetProperty("items").GetArrayLength());

        var deleted = await factory.Services.GetRequiredService<ActivityRetentionService>().RunOnceAsync(TimeSpan.FromDays(1), CancellationToken.None);

        Assert.Equal(12001, deleted);
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM crm.activities"));
        var after = await CrmApi.ActivitiesAsync(owner, "limit=100");
        Assert.Equal(3, after.GetProperty("items").GetArrayLength());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE at < now() - interval '1 day'"));
    }
}
