using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>S01.18 and the audit endpoints: cursor paging, filters, export, who may read.</summary>
[Collection(ApiCollection.Name)]
public sealed class AuditTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<HttpClient> OwnerWithSecurityRowsAsync(int failedLogins)
    {
        var anonymous = factory.CreateBareClient();
        for (var i = 0; i < failedLogins; i++)
        {
            await IdentityApi.LoginAsync(anonymous, $"nobody{i}@rawaq.example", "Wrong#Pass1");
        }

        return await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
    }

    [Fact]
    public async Task S01_18_the_security_tab_pages_newest_first_without_repeats_and_with_a_next_cursor()
    {
        using var owner = await OwnerWithSecurityRowsAsync(14);

        var first = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?category=security&limit=10"));

        var items = first.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(10, items.Count);
        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.All(items, i => Assert.Equal("security", i.GetProperty("category").GetString()));
        var times = items.Select(i => i.GetProperty("at").GetDateTimeOffset()).ToList();
        Assert.Equal(times.OrderByDescending(t => t), times);
        var cursor = first.GetProperty("nextCursor").GetString()!;

        var second = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/audit?category=security&limit=10&after={Uri.EscapeDataString(cursor)}"));

        var more = second.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(5, more.Count);
        Assert.False(second.GetProperty("hasMore").GetBoolean());
        Assert.Empty(more.Select(i => i.GetProperty("id").GetGuid()).Intersect(items.Select(i => i.GetProperty("id").GetGuid())));
        Assert.True(more[0].GetProperty("at").GetDateTimeOffset() <= times[^1]);
    }

    [Fact]
    public async Task S01_18_filters_by_actor_action_day_range_entity_and_free_text_work_and_combine()
    {
        using var owner = await OwnerWithSecurityRowsAsync(3);
        var ownerId = await IdentityApi.UserIdAsync(factory, IdentityApi.OwnerEmail);
        var today = IdentityApi.KuwaitToday();

        var byActor = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/audit?category=security&actorId={ownerId}&from={today}&to={today}"));
        var actions = byActor.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("action").GetString()!).ToList();
        Assert.Equal(["login"], actions);
        Assert.Equal("عبدالله المطيري", byActor.GetProperty("items")[0].GetProperty("actorName").GetString());

        var failed = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?action=login.failed"));
        Assert.Equal(3, failed.GetProperty("items").GetArrayLength());

        var noDay = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?from=2000-01-01&to=2000-01-02"));
        Assert.Equal(0, noDay.GetProperty("items").GetArrayLength());

        var text = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?category=security&q=NOBODY1"));
        Assert.Equal("nobody1@rawaq.example", text.GetProperty("items").EnumerateArray().Single().GetProperty("target").GetString());

        var byEntity = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/audit?category=data&entity={Uri.EscapeDataString("identity.users")}&entityId={ownerId}"));
        Assert.All(byEntity.GetProperty("items").EnumerateArray(), i => Assert.Equal("data", i.GetProperty("category").GetString()));
    }

    [Fact]
    public async Task S01_18_the_day_range_uses_kuwait_days_and_includes_both_ends()
    {
        using var owner = await OwnerWithSecurityRowsAsync(1);
        await factory.ExecuteAsync(
            "INSERT INTO public.audit_log (id, at, category, action, target, details) VALUES " +
            "(gen_random_uuid(), '2026-03-10T20:59:59Z', 'security', 'edge.in', 'a', ''), " +
            "(gen_random_uuid(), '2026-03-10T21:00:00Z', 'security', 'edge.out', 'b', '')");

        var march10 = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?action=edge.in&from=2026-03-10&to=2026-03-10"));
        var march10Out = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?action=edge.out&from=2026-03-10&to=2026-03-10"));
        var march11 = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?action=edge.out&from=2026-03-11&to=2026-03-11"));

        Assert.Equal(1, march10.GetProperty("items").GetArrayLength());
        Assert.Equal(0, march10Out.GetProperty("items").GetArrayLength());
        Assert.Equal(1, march11.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task The_audit_endpoint_rejects_a_bad_cursor_a_bad_category_and_an_inverted_range_with_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var cursor = await owner.GetAsync("/api/v1/audit?after=garbage");
        var category = await owner.GetAsync("/api/v1/audit?category=other");
        var range = await owner.GetAsync("/api/v1/audit?from=2026-03-11&to=2026-03-10");

        Assert.Equal(HttpStatusCode.BadRequest, cursor.StatusCode);
        Assert.Equal("Paging.InvalidCursor", await IdentityApi.CodeAsync(cursor));
        Assert.Equal(HttpStatusCode.BadRequest, category.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, range.StatusCode);
    }

    [Fact]
    public async Task The_management_actions_write_security_rows_with_the_actor_and_the_server_has_no_write_route()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var dana = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{dana}/suspend", await IdentityApi.EtagAsync(owner, $"/api/v1/users/{dana}"), new { reason = "x" });

        var rows = (await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/audit?category=security&action=user.suspend"))).GetProperty("items").EnumerateArray().ToList();

        var row = Assert.Single(rows);
        Assert.Equal("دانة المزيني", row.GetProperty("target").GetString());
        Assert.Equal("عبدالله المطيري", row.GetProperty("actorName").GetString());
        Assert.Equal((HttpStatusCode)405, (await owner.PostAsJsonAsync("/api/v1/audit", new { action = "x" })).StatusCode);
        Assert.Equal((HttpStatusCode)405, (await owner.DeleteAsync("/api/v1/audit")).StatusCode);
    }

    [Fact]
    public async Task Entity_changes_write_data_rows_that_keep_secrets_out()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{noura}");
        await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{noura}/reset-password", etag);

        var rows = await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE entity = 'identity.users' AND entity_id = '{noura}' AND category = 'data'");

        Assert.True(rows >= 1);
        Assert.Equal(0, await factory.CountAsync(
            "SELECT count(*) FROM public.audit_log WHERE entity LIKE 'identity.%' AND (concat_ws(' ', before::text, after::text) ILIKE '%passwordHash%' OR concat_ws(' ', before::text, after::text) ILIKE '%securityStamp%' OR concat_ws(' ', before::text, after::text) ILIKE '%failedLogins%')"));
    }

    [Fact]
    public async Task The_audit_export_needs_from_and_to_and_returns_a_bom_csv_of_the_range()
    {
        using var owner = await OwnerWithSecurityRowsAsync(2);
        var today = IdentityApi.KuwaitToday();

        var missing = await owner.GetAsync("/api/v1/audit/export");
        var export = await owner.GetAsync($"/api/v1/audit/export?category=security&from={today}&to={today}");

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("text/csv", export.Content.Headers.ContentType!.MediaType);
        var bytes = await export.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n");
        Assert.Equal(4, lines.Length);
        Assert.StartsWith("\"التاريخ\"", lines[0], StringComparison.Ordinal);
        Assert.Contains("login.failed", string.Join(' ', lines), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reading_the_audit_needs_users_view_and_exporting_it_users_export()
    {
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var today = IdentityApi.KuwaitToday();

        Assert.Equal(HttpStatusCode.Forbidden, (await noura.GetAsync("/api/v1/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fahad.GetAsync("/api/v1/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fahad.GetAsync($"/api/v1/audit/export?from={today}&to={today}")).StatusCode);
    }
}
