using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.TestHost;
using Rawaq.Application.Abstractions.Analytics;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using StackExchange.Redis;
using static Rawaq.IntegrationTests.Analytics.AnalyticsApi;

namespace Rawaq.IntegrationTests.Analytics;

/// <summary>Spec 10 S10.3 to S10.7, S10.15 and S10.16: the anonymous beacon, its validation, privacy signals, the rate limit, a Redis outage and what is stored.</summary>
[Collection(ApiCollection.Name)]
public sealed class AnalyticsIngestTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAnalyticsAsync();

    public Task DisposeAsync() => factory.ResetAnalyticsAsync();

    [Fact]
    public async Task S10_3_a_text_plain_beacon_is_204_and_the_connected_admin_gets_the_hit_event_with_the_same_fields()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var visitor = factory.CreateBareClient();
        await using var stream = await ConnectAsync(owner);
        await SnapshotAsync(stream);
        var session = NewSession();
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var response = await PostAsync(visitor, Body(session, "doors", "instagram", "desktop", "catalog", "jahra"));
        var hit = await HitOfAsync(stream, "doors", TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("doors", hit.GetProperty("page").GetString());
        Assert.Equal("instagram", hit.GetProperty("source").GetString());
        Assert.Equal("desktop", hit.GetProperty("device").GetString());
        Assert.Equal("jahra", hit.GetProperty("region").GetString());
        Assert.Equal("catalog", hit.GetProperty("step").GetString());
        Assert.True(hit.GetProperty("newSession").GetBoolean());
        Assert.InRange(hit.GetProperty("at").GetInt64(), before - 1000, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 1000);
        Assert.True(Guid.TryParse(hit.GetProperty("id").GetString(), out var id) && id.Version == 7);
        Assert.Equal(["id", "at", "page", "source", "device", "region", "step", "newSession"], hit.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task S10_3_a_json_beacon_and_a_beacon_with_a_client_time_are_accepted_and_the_server_time_wins()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var visitor = factory.CreateBareClient();
        await using var stream = await ConnectAsync(owner);
        await SnapshotAsync(stream);

        var json = await PostAsync(visitor, Body(NewSession(), "home"), "application/json");
        var firstHit = await HitOfAsync(stream, "home");
        var forged = await PostAsync(visitor, """{"sessionId":"abcdefghijklmnopqrstuv","page":"about","source":"direct","device":"tablet","step":"visit","at":1,"region":"capital","extra":true}""");
        var secondHit = await HitOfAsync(stream, "about");

        Assert.Equal(HttpStatusCode.NoContent, json.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, forged.StatusCode);
        Assert.True(firstHit.GetProperty("at").GetInt64() > 1_700_000_000_000);
        Assert.True(secondHit.GetProperty("at").GetInt64() > 1_700_000_000_000);
    }

    [Fact]
    public async Task S10_4_two_hits_of_a_session_are_a_new_session_then_a_continuation_and_only_the_first_counts_the_dimensions()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var visitor = factory.CreateBareClient();
        await using var stream = await ConnectAsync(owner);
        var before = await SnapshotAsync(stream);
        var session = NewSession();

        await PostAsync(visitor, Body(session, "home", "tiktok", "tablet", "visit", "ahmadi"));
        var first = await HitOfAsync(stream, "home");
        await PostAsync(visitor, Body(session, "doors", "tiktok", "tablet", "catalog", "ahmadi"));
        var second = await HitOfAsync(stream, "doors");
        var after = await StateAsync(owner);

        Assert.True(first.GetProperty("newSession").GetBoolean());
        Assert.False(second.GetProperty("newSession").GetBoolean());
        Assert.Equal(before.GetProperty("views").GetInt32() + 2, after.GetProperty("views").GetInt32());
        Assert.Equal(before.GetProperty("sessions").GetInt32() + 1, after.GetProperty("sessions").GetInt32());
        Assert.Equal(before.GetProperty("sources").GetProperty("tiktok").GetInt32() + 1, after.GetProperty("sources").GetProperty("tiktok").GetInt32());
        Assert.Equal(before.GetProperty("devices").GetProperty("tablet").GetInt32() + 1, after.GetProperty("devices").GetProperty("tablet").GetInt32());
        Assert.Equal(before.GetProperty("regions").GetProperty("ahmadi").GetInt32() + 1, after.GetProperty("regions").GetProperty("ahmadi").GetInt32());
        Assert.Equal(before.GetProperty("pages").GetProperty("doors").GetInt32() + 1, after.GetProperty("pages").GetProperty("doors").GetInt32());
        Assert.Equal(before.GetProperty("funnel").GetProperty("catalog").GetInt32() + 1, after.GetProperty("funnel").GetProperty("catalog").GetInt32());
    }

    [Fact]
    public async Task S10_4_the_stored_rows_carry_the_new_session_flag_the_script_decided()
    {
        using var visitor = factory.CreateBareClient();
        var session = NewSession();

        await PostAsync(visitor, Body(session));
        await PostAsync(visitor, Body(session, "doors", step: "catalog"));
        await PostAsync(visitor, Body(session, "quote", step: "quote"));
        Assert.True(await WaitForRowsAsync(factory, 3, $"session_id = '{session}'"));

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM analytics.page_hits WHERE session_id = '{session}' AND new_session"));
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM analytics.page_hits WHERE session_id = '{session}' AND NOT new_session"));
    }

    [Theory]
    [InlineData("admin", "google", "mobile", "visit")]
    [InlineData("home", "myspace", "mobile", "visit")]
    [InlineData("home", "google", "tv", "visit")]
    [InlineData("home", "google", "mobile", "checkout")]
    public async Task S10_5_a_value_outside_the_lists_is_a_400_and_nothing_is_recorded(string page, string source, string device, string step)
    {
        using var visitor = factory.CreateBareClient();
        var session = NewSession();

        var response = await PostAsync(visitor, Body(session, page, source, device, step));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Analytics.InvalidHit", await CodeOf(response));
        await Task.Delay(1300);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM analytics.page_hits WHERE session_id = '{session}'"));
    }

    [Theory]
    [InlineData("short")]
    [InlineData("has spaces in the session id")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789")]
    [InlineData("bad/chars/in/the/session/id")]
    public async Task S10_5_the_session_id_must_be_16_to_64_url_safe_characters(string session)
    {
        using var visitor = factory.CreateBareClient();

        var response = await PostAsync(visitor, Body(session));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Analytics.InvalidHit", await CodeOf(response));
    }

    [Fact]
    public async Task S10_5_an_unknown_region_value_is_refused_and_a_missing_one_is_stored_as_unknown()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var visitor = factory.CreateBareClient();
        await using var stream = await ConnectAsync(owner);
        await SnapshotAsync(stream);
        var session = NewSession();

        var bad = await PostAsync(visitor, Body(NewSession(), region: "atlantis"));
        var numeric = await PostAsync(visitor, """{"sessionId":"abcdefghijklmnopqrstuv","page":"home","source":"direct","device":"mobile","step":"visit","region":5}""");
        var missing = await PostAsync(visitor, Body(session, region: null));
        var hit = await HitOfAsync(stream, "home");

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, numeric.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, missing.StatusCode);
        Assert.Equal("unknown", hit.GetProperty("region").GetString());
        Assert.True(await WaitForRowsAsync(factory, 1, $"session_id = '{session}'"));
        Assert.Equal("unknown", await factory.ScalarAsync($"SELECT region FROM analytics.page_hits WHERE session_id = '{session}'"));
        Assert.Equal(1, (await StateAsync(owner)).GetProperty("regions").GetProperty("unknown").GetInt32());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json at all")]
    [InlineData("[1,2,3]")]
    [InlineData("\"a string\"")]
    [InlineData("{\"sessionId\": ")]
    public async Task S10_5_a_body_that_is_not_a_json_object_is_a_400_invalid_body(string body)
    {
        using var visitor = factory.CreateBareClient();

        var response = await PostAsync(visitor, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Analytics.InvalidBody", await CodeOf(response));
    }

    [Fact]
    public async Task S10_5_a_body_over_2_kilobytes_is_a_400_invalid_body()
    {
        using var visitor = factory.CreateBareClient();
        var big = Body(NewSession()).TrimEnd('}') + ",\"pad\":\"" + new string('x', 2100) + "\"}";

        var response = await PostAsync(visitor, big);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Analytics.InvalidBody", await CodeOf(response));
    }

    [Fact]
    public async Task S10_6_the_61st_request_in_a_minute_from_one_address_is_429()
    {
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:AnalyticsIngest:PermitLimit", "60"));
        using var visitor = factory.CreateBareClient(limited);
        var codes = new List<HttpStatusCode>();

        for (var i = 0; i < 61; i++)
        {
            codes.Add((await PostAsync(visitor, Body(NewSession()))).StatusCode);
        }

        Assert.All(codes.Take(60), c => Assert.Equal(HttpStatusCode.NoContent, c));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[60]);
    }

    [Fact]
    public async Task S10_6_the_429_is_arabic_problem_json_with_retry_after()
    {
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:AnalyticsIngest:PermitLimit", "1"));
        using var visitor = factory.CreateBareClient(limited);
        await PostAsync(visitor, Body(NewSession()));

        var response = await PostAsync(visitor, Body(NewSession()));

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("RateLimit.Exceeded", await CodeOf(response));
        Assert.True(response.Headers.RetryAfter is not null);
    }

    [Theory]
    [InlineData("DNT", "1")]
    [InlineData("Sec-GPC", "1")]
    [InlineData("User-Agent", "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)")]
    [InlineData("User-Agent", "Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko) HeadlessChrome/120.0 Safari/537.36")]
    public async Task S10_7_do_not_track_global_privacy_control_and_robots_are_204_and_leave_no_trace(string header, string value)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var visitor = factory.CreateBareClient();
        var before = await StateAsync(owner);
        var session = NewSession();

        var response = await PostAsync(visitor, Body(session), configure: r => r.Headers.TryAddWithoutValidation(header, value));
        await Task.Delay(1400);
        var after = await StateAsync(owner);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(before.GetProperty("views").GetInt32(), after.GetProperty("views").GetInt32());
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM analytics.page_hits WHERE session_id = '{session}'"));
        var db = factory.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        Assert.False(await db.KeyExistsAsync($"an:s:{session}"));
    }

    [Fact]
    public async Task S10_7_a_normal_browser_user_agent_is_counted()
    {
        using var visitor = factory.CreateBareClient();
        var session = NewSession();

        var response = await PostAsync(visitor, Body(session), configure: r => r.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(await WaitForRowsAsync(factory, 1, $"session_id = '{session}'"));
    }

    [Fact]
    public async Task S10_15_with_redis_down_the_beacon_is_still_204_and_the_row_is_written_to_the_database()
    {
        await using var host = factory.CreateHost(configure: b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAnalyticsLiveState>();
            services.AddSingleton<IAnalyticsLiveState, FailingLiveState>();
        }));
        using var visitor = factory.CreateBareClient(host);
        var session = NewSession();

        var response = await PostAsync(visitor, Body(session));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(await WaitForRowsAsync(factory, 1, $"session_id = '{session}'", TimeSpan.FromSeconds(4)));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM analytics.page_hits WHERE session_id = '{session}' AND new_session"));
    }

    [Fact]
    public async Task S10_16_no_column_of_the_analytics_schema_holds_an_address_or_a_user_agent()
    {
        var columns = await factory.ScalarAsync("SELECT string_agg(column_name, ',') FROM information_schema.columns WHERE table_schema = 'analytics'");

        foreach (var forbidden in new[] { "ip", "address", "agent", "remote", "referrer", "referer", "user_id", "email" })
        {
            Assert.DoesNotContain(forbidden, columns.Split(','), StringComparer.OrdinalIgnoreCase);
        }

        Assert.Contains("session_id", columns, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S10_16_the_stored_row_has_only_the_contract_columns_and_the_session_id_is_not_tied_to_a_user()
    {
        using var visitor = factory.CreateBareClient();
        var session = NewSession();
        await PostAsync(visitor, Body(session), configure: r => r.Headers.TryAddWithoutValidation("X-Forwarded-For", "203.0.113.9"));
        Assert.True(await WaitForRowsAsync(factory, 1, $"session_id = '{session}'"));

        var row = await factory.ScalarAsync($"SELECT row_to_json(h)::text FROM analytics.page_hits h WHERE session_id = '{session}'");

        Assert.DoesNotContain("203.0.113.9", row, StringComparison.Ordinal);
        Assert.Equal(["id", "at", "day", "session_id", "page", "source", "device", "region", "step", "new_session"], JsonDocument.Parse(row).RootElement.EnumerateObject().Select(p => p.Name));
    }

    private sealed class FailingLiveState : IAnalyticsLiveState
    {
        public Task<bool> RecordAsync(HitRecord hit, CancellationToken cancellationToken) => throw new InvalidOperationException("Simulated Redis outage.");
    }
}
