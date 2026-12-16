using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Rawaq.Infrastructure.Analytics;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using StackExchange.Redis;
using static Rawaq.IntegrationTests.Analytics.AnalyticsApi;

namespace Rawaq.IntegrationTests.Analytics;

/// <summary>Spec 10 S10.1, S10.2, S10.8, S10.13, S10.14 and R11 to R17: the SSE contract, tickets, pulses, instances, slow clients and the reducer parity with <c>analytics.ts</c>.</summary>
[Collection(ApiCollection.Name)]
public sealed class AnalyticsStreamTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAnalyticsAsync();

    public Task DisposeAsync() => factory.ResetAnalyticsAsync();

    private Task<HttpClient> OwnerAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>? host = null) =>
        factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);

    [Fact]
    public async Task S10_1_the_first_bytes_are_retry_3000_then_a_snapshot_with_every_key_and_72_live_buckets()
    {
        using var owner = await OwnerAsync();
        var ticket = await SseClient.TicketAsync(owner, "analytics");
        var request = new HttpRequestMessage(HttpMethod.Get, $"{StreamUrl}?ticket={Uri.EscapeDataString(ticket)}");
        request.Headers.Add("Accept", "text/event-stream");
        request.Headers.Add("Accept-Encoding", "br, gzip");

        using var response = await owner.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        await using var body = await response.Content.ReadAsStreamAsync();
        var first = new byte[13];
        await body.ReadExactlyAsync(first);
        using var reader = new StreamReader(body);
        var frame = await reader.ReadLineAsync();
        var data = await reader.ReadLineAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.Equal("no-cache, no-transform", response.Headers.NonValidated["Cache-Control"].ToString());
        Assert.Equal("no", response.Headers.GetValues("X-Accel-Buffering").Single());
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Equal("retry: 3000\n\n", Encoding.UTF8.GetString(first));
        Assert.Equal("event: snapshot", frame);
        Assert.StartsWith("data: {", data, StringComparison.Ordinal);
        var state = JsonDocument.Parse(data![6..]).RootElement;

        Assert.Equal(
            ["at", "day", "active", "activeHistory", "avgSessionSec", "bounceRate", "views", "sessions", "live", "hourlyViews", "hourlySessions", "sources", "devices", "regions", "pages", "funnel", "feed"],
            state.EnumerateObject().Select(p => p.Name));
        Assert.Equal(72, state.GetProperty("live").GetArrayLength());
        Assert.Equal(24, state.GetProperty("hourlyViews").GetArrayLength());
        Assert.Equal(24, state.GetProperty("hourlySessions").GetArrayLength());
        Assert.Equal(Sources, state.GetProperty("sources").EnumerateObject().Select(p => p.Name));
        Assert.Equal(Devices, state.GetProperty("devices").EnumerateObject().Select(p => p.Name));
        Assert.Equal(Regions, state.GetProperty("regions").EnumerateObject().Select(p => p.Name));
        Assert.Equal(0, state.GetProperty("regions").GetProperty("unknown").GetInt32());
        Assert.Equal(Pages, state.GetProperty("pages").EnumerateObject().Select(p => p.Name));
        Assert.Equal(Funnel, state.GetProperty("funnel").EnumerateObject().Select(p => p.Name));
        Assert.Equal(Rawaq.IntegrationTests.Identity.IdentityApi.KuwaitToday(), state.GetProperty("day").GetString());
    }

    [Fact]
    public async Task S10_1_the_live_window_is_72_buckets_of_5_seconds_ending_in_the_current_one_and_a_hit_lands_in_the_last()
    {
        using var owner = await OwnerAsync();
        using var visitor = factory.CreateBareClient();
        await PostAsync(visitor, Body(NewSession()));
        await Task.Delay(100);

        var state = await StateAsync(owner);

        var live = state.GetProperty("live").EnumerateArray().ToList();
        var at = state.GetProperty("at").GetInt64();
        Assert.Equal(AnalyticsReducerOracle.BucketOf(at), live[^1].GetProperty("t").GetInt64());
        for (var i = 1; i < live.Count; i++)
        {
            Assert.Equal(5000, live[i].GetProperty("t").GetInt64() - live[i - 1].GetProperty("t").GetInt64());
        }

        Assert.Equal(1, live.Sum(p => p.GetProperty("v").GetInt32()));
        Assert.Equal(1, state.GetProperty("feed").GetArrayLength());
    }

    [Fact]
    public async Task S10_1_the_stream_has_no_id_lines_and_carries_pulse_and_hit_frames_as_they_come()
    {
        using var owner = await OwnerAsync();
        using var visitor = factory.CreateBareClient();
        await using var stream = await ConnectAsync(owner);
        await PostAsync(visitor, Body(NewSession()));

        var messages = new List<SseMessage> { await stream.NextAsync() };
        while (messages.Select(m => m.Event).Distinct().Count(e => e is "snapshot" or "hit" or "pulse") < 3)
        {
            messages.Add(await stream.NextAsync(TimeSpan.FromSeconds(6)));
        }

        Assert.Equal("3000", messages[0].Retry);
        Assert.Equal("snapshot", messages[1].Event);
        Assert.All(messages, m => Assert.Null(m.Id));
        Assert.All(messages.Skip(1), m => Assert.Contains(m.Event, new[] { "snapshot", "hit", "pulse" }));
    }

    [Fact]
    public async Task S10_1_a_keep_alive_comment_arrives_within_about_15_seconds()
    {
        using var owner = await OwnerAsync();
        var ticket = await SseClient.TicketAsync(owner, "analytics");
        using var response = await owner.SendAsync(new HttpRequestMessage(HttpMethod.Get, $"{StreamUrl}?ticket={Uri.EscapeDataString(ticket)}"), HttpCompletionOption.ResponseHeadersRead);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var watch = Stopwatch.StartNew();
        string? line;
        var seen = false;
        while (!seen && (line = await reader.ReadLineAsync(timeout.Token)) is not null)
        {
            seen = line == ": keep-alive";
        }

        Assert.True(seen);
        Assert.InRange(watch.Elapsed.TotalSeconds, 13, 19);
    }

    [Fact]
    public async Task S10_2_no_ticket_a_used_ticket_and_the_wrong_scope_are_401_and_a_user_without_dashboard_view_is_403()
    {
        using var owner = await OwnerAsync();
        using var anonymous = factory.CreateBareClient();
        var nobody = Guid.CreateVersion7();
        using var plain = factory.ClientFor(nobody);
        var used = await SseClient.TicketAsync(owner, "analytics");
        using (var ok = await anonymous.GetAsync($"{StreamUrl}?ticket={used}", HttpCompletionOption.ResponseHeadersRead))
        {
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var none = await anonymous.GetAsync(StreamUrl);
        var reused = await anonymous.GetAsync($"{StreamUrl}?ticket={used}");
        var events = await anonymous.GetAsync($"{StreamUrl}?ticket={await SseClient.TicketAsync(owner, "events")}");
        var garbage = await anonymous.GetAsync($"{StreamUrl}?ticket=not-a-ticket");
        var forbidden = await anonymous.GetAsync($"{StreamUrl}?ticket={await SseClient.TicketAsync(plain, "analytics")}");

        foreach (var response in new[] { none, reused, events, garbage })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Sse.TicketInvalid", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task S10_2_an_analytics_ticket_does_not_open_the_events_stream()
    {
        using var owner = await OwnerAsync();
        using var anonymous = factory.CreateBareClient();

        var response = await anonymous.GetAsync($"/api/v1/events/stream?ticket={await SseClient.TicketAsync(owner, "analytics")}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task S10_8_a_pulse_comes_every_two_seconds_with_the_pulse_fields_only_and_an_idle_session_leaves_active_after_five_minutes()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var host = HostWithClock(factory, clock);
        using var owner = await OwnerAsync(host);
        using var visitor = factory.CreateBareClient(host);
        await using var stream = await ConnectAsync(owner);
        await SnapshotAsync(stream);

        await PostAsync(visitor, Body(NewSession()));
        var stamps = new List<long>();
        var pulses = new List<JsonElement>();
        while (pulses.Count < 3)
        {
            var message = await stream.NextOfTypeAsync("pulse", TimeSpan.FromSeconds(6));
            stamps.Add(Stopwatch.GetTimestamp());
            pulses.Add(message.Json.Clone());
        }

        Assert.All(pulses, p => Assert.Equal(["at", "active", "avgSessionSec", "bounceRate"], p.EnumerateObject().Select(x => x.Name)));
        Assert.All(pulses, p => Assert.Equal(1, p.GetProperty("active").GetInt32()));
        for (var i = 1; i < stamps.Count; i++)
        {
            Assert.InRange(Stopwatch.GetElapsedTime(stamps[i - 1], stamps[i]).TotalMilliseconds, 1700, 2300);
        }

        clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(2));
        JsonElement later;
        do
        {
            later = (await stream.NextOfTypeAsync("pulse", TimeSpan.FromSeconds(6))).Json.Clone();
        }
        while (later.GetProperty("at").GetInt64() < clock.GetUtcNow().ToUnixTimeMilliseconds() - 1000);

        Assert.Equal(0, later.GetProperty("active").GetInt32());
    }

    [Fact]
    public async Task S10_8_the_gauges_are_the_day_average_session_length_and_the_bounce_rate()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var host = HostWithClock(factory, clock);
        using var owner = await OwnerAsync(host);
        using var visitor = factory.CreateBareClient(host);
        var bounced = NewSession();
        var stayed = NewSession();

        await PostAsync(visitor, Body(bounced));
        await PostAsync(visitor, Body(stayed));
        clock.Advance(TimeSpan.FromSeconds(100));
        await PostAsync(visitor, Body(stayed, "doors", step: "catalog"));
        clock.Advance(TimeSpan.FromSeconds(50));
        await PostAsync(visitor, Body(stayed, "quote", step: "quote"));
        var state = await StateAsync(owner);

        Assert.Equal(2, state.GetProperty("sessions").GetInt32());
        Assert.Equal(75, state.GetProperty("avgSessionSec").GetInt32());
        Assert.Equal(50, state.GetProperty("bounceRate").GetDouble());
        Assert.Equal(2, state.GetProperty("active").GetInt32());
    }

    [Fact]
    public async Task S10_13_a_hit_on_one_instance_reaches_a_client_connected_to_the_other_and_the_active_history_is_not_doubled()
    {
        await using var hostB = factory.CreateHost();
        using var ownerB = await OwnerAsync(hostB);
        using var visitorA = factory.CreateBareClient();
        await using var streamB = await ConnectAsync(ownerB);
        await SnapshotAsync(streamB);
        var db = factory.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        var before = await db.ListLengthAsync("an:activeHistory");

        await PostAsync(visitorA, Body(NewSession(), "contact"));
        var hit = await HitOfAsync(streamB, "contact", TimeSpan.FromSeconds(3));
        await Task.Delay(TimeSpan.FromMilliseconds(6500));
        var added = await db.ListLengthAsync("an:activeHistory") - before;

        Assert.Equal("contact", hit.GetProperty("page").GetString());
        Assert.InRange(added, 2, 5);
    }

    [Fact]
    public async Task S10_13_only_one_instance_holds_the_sampler_lock_at_a_time()
    {
        await using var hostB = factory.CreateHost();
        var main = factory.Services.GetRequiredService<ActiveHistorySampler>();
        var other = hostB.Services.GetRequiredService<ActiveHistorySampler>();

        var results = new[] { await main.SampleAsync(), await other.SampleAsync() };

        Assert.Equal(1, results.Count(r => r));
    }

    [Fact]
    public async Task S10_14_a_client_that_never_reads_does_not_hold_up_another_and_its_buffer_stays_bounded()
    {
        using var ownerA = await OwnerAsync();
        using var ownerB = await OwnerAsync();
        using var visitor = factory.CreateBareClient();
        var broker = factory.Services.GetRequiredService<AnalyticsBroker>();
        var ticket = await SseClient.TicketAsync(ownerA, "analytics");
        using var slow = await ownerA.SendAsync(new HttpRequestMessage(HttpMethod.Get, $"{StreamUrl}?ticket={Uri.EscapeDataString(ticket)}"), HttpCompletionOption.ResponseHeadersRead);
        await using var fast = await ConnectAsync(ownerB);
        await SnapshotAsync(fast);

        await Task.WhenAll(Enumerable.Range(0, 1200).Select(async i =>
        {
            await PostAsync(visitor, Body(NewSession(), i % 2 == 0 ? "home" : "doors"));
        }));
        await PostAsync(visitor, Body(NewSession(), "contact"));

        // the fast client keeps up (a burst may drop its oldest frames, never the newest) and the stalled one is held to its bounded buffer
        var received = 0;
        JsonElement last;
        do
        {
            last = await HitOfAsync(fast, timeout: TimeSpan.FromSeconds(10));
            received++;
        }
        while (last.GetProperty("page").GetString() != "contact");

        Assert.True(received >= 100, $"the fast client received only {received} hits");
        Assert.InRange(broker.MaxPending, 0, 256);
    }

    [Fact]
    public async Task S10_14_closed_clients_leave_the_broker()
    {
        using var owner = await OwnerAsync();
        var broker = factory.Services.GetRequiredService<AnalyticsBroker>();
        var before = broker.ClientCount;

        await using (var stream = await ConnectAsync(owner))
        {
            await SnapshotAsync(stream);
            Assert.Equal(before + 1, broker.ClientCount);
        }

        Assert.True(await WaitAsync(() => Task.FromResult(broker.ClientCount == before), TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Revoking_a_session_closes_its_open_analytics_stream_and_leaves_other_users_streams_open()
    {
        using var owner = await OwnerAsync();
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var sessionId = (await IdentityApi.JsonAsync(await fahad.GetAsync("/api/v1/auth/me"))).GetProperty("sessionId").GetGuid();
        await using var victim = await ConnectAsync(fahad);
        await using var bystander = await ConnectAsync(owner);
        await SnapshotAsync(victim);
        await SnapshotAsync(bystander);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/v1/sessions/{sessionId}")).StatusCode);
        await factory.DrainOutboxAsync();

        await Assert.ThrowsAsync<EndOfStreamException>(async () =>
        {
            while (true)
            {
                await victim.NextAsync(TimeSpan.FromSeconds(5));
            }
        });
        Assert.Equal("pulse", (await bystander.NextOfTypeAsync("pulse", TimeSpan.FromSeconds(5))).Event);
    }

    [Fact]
    public async Task R17_a_fourth_stream_of_one_user_closes_the_oldest()
    {
        using var owner = await OwnerAsync();
        await using var first = await ConnectAsync(owner);
        await SnapshotAsync(first);
        await using var second = await ConnectAsync(owner);
        await using var third = await ConnectAsync(owner);
        await SnapshotAsync(second);
        await SnapshotAsync(third);

        await using var fourth = await ConnectAsync(owner);
        await SnapshotAsync(fourth);

        await Assert.ThrowsAsync<EndOfStreamException>(async () =>
        {
            while (true)
            {
                await first.NextAsync(TimeSpan.FromSeconds(5));
            }
        });
        Assert.Equal("pulse", (await second.NextOfTypeAsync("pulse", TimeSpan.FromSeconds(5))).Event);
    }

    [Fact]
    public async Task R14_two_connections_within_a_second_share_one_snapshot_when_the_reuse_is_on()
    {
        await using var host = factory.CreateHost(configure: b => b.UseSetting("Analytics:SnapshotCacheMilliseconds", "1000"));
        using var owner = await OwnerAsync(host);

        var first = await StateAsync(owner);
        var second = await StateAsync(owner);
        await Task.Delay(1200);
        var third = await StateAsync(owner);

        Assert.Equal(first.GetProperty("at").GetInt64(), second.GetProperty("at").GetInt64());
        Assert.True(third.GetProperty("at").GetInt64() > first.GetProperty("at").GetInt64());
    }

    [Fact]
    public async Task A_hit_posted_before_connecting_is_in_the_snapshot_and_not_delivered_again_as_a_hit_event()
    {
        using var owner = await OwnerAsync();
        using var visitor = factory.CreateBareClient();
        await PostAsync(visitor, Body(NewSession(), "about"));

        await using var stream = await ConnectAsync(owner);
        var state = await SnapshotAsync(stream);
        await PostAsync(visitor, Body(NewSession(), "projects"));
        var next = await HitOfAsync(stream);

        Assert.Equal(1, state.GetProperty("views").GetInt32());
        Assert.Equal("about", state.GetProperty("feed")[0].GetProperty("page").GetString());
        Assert.Equal("projects", next.GetProperty("page").GetString());
    }

    [Fact]
    public async Task The_reducers_of_analytics_ts_and_the_server_agree_on_a_fixed_sequence_of_hits()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var host = HostWithClock(factory, clock);
        using var owner = await OwnerAsync(host);
        using var visitor = factory.CreateBareClient(host);
        var a = NewSession();
        var b = NewSession();
        var c = NewSession();
        (string Session, string Page, string Source, string Device, string Step, string Region, double Advance)[] sequence =
        [
            (a, "home", "google", "mobile", "visit", "hawalli", 0),
            (b, "home", "instagram", "desktop", "visit", "capital", 1.2),
            (a, "doors", "google", "mobile", "catalog", "hawalli", 2.8),
            (c, "projects", "whatsapp", "tablet", "visit", "unknown", 4),
            (a, "door", "google", "mobile", "catalog", "hawalli", 7),
            (b, "configurator", "instagram", "desktop", "configurator", "capital", 12),
            (a, "quote", "google", "mobile", "quote", "hawalli", 31),
            (b, "quote", "instagram", "desktop", "order", "capital", 70),
            (c, "contact", "whatsapp", "tablet", "visit", "unknown", 4),
        ];

        var sent = new List<(long At, string Session, string Page, string Source, string Device, string Step, string Region)>();
        foreach (var item in sequence)
        {
            clock.Advance(TimeSpan.FromSeconds(item.Advance));
            sent.Add((clock.GetUtcNow().ToUnixTimeMilliseconds(), item.Session, item.Page, item.Source, item.Device, item.Step, item.Region));
            Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(visitor, Body(item.Session, item.Page, item.Source, item.Device, item.Step, item.Region))).StatusCode);
        }

        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        var state = await StateAsync(owner);

        var seen = new HashSet<string>();
        var oracle = AnalyticsReducerOracle.Empty(sent[0].At);
        foreach (var s in sent)
        {
            oracle.Apply(new OracleHit(string.Empty, s.At, s.Page, s.Source, s.Device, s.Region, s.Step, seen.Add(s.Session)));
        }

        oracle.RollTo(now);
        Assert.Equal(oracle.Views, state.GetProperty("views").GetInt32());
        Assert.Equal(oracle.Sessions, state.GetProperty("sessions").GetInt32());
        Assert.Equal(oracle.HourlyViews, state.GetProperty("hourlyViews").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal(oracle.HourlySessions, state.GetProperty("hourlySessions").EnumerateArray().Select(e => e.GetInt32()));
        foreach (var (name, expected) in new (string, Dictionary<string, int>)[] { ("sources", oracle.Sources), ("devices", oracle.Devices), ("regions", oracle.Regions), ("pages", oracle.Pages), ("funnel", oracle.Funnel) })
        {
            Assert.Equal(expected.Keys, state.GetProperty(name).EnumerateObject().Select(p => p.Name));
            Assert.Equal(expected.Values, state.GetProperty(name).EnumerateObject().Select(p => p.Value.GetInt32()));
        }

        Assert.Equal(oracle.Live.Select(p => p.T), state.GetProperty("live").EnumerateArray().Select(p => p.GetProperty("t").GetInt64()));
        Assert.Equal(oracle.Live.Select(p => p.V), state.GetProperty("live").EnumerateArray().Select(p => p.GetProperty("v").GetInt32()));
        Assert.Equal(oracle.Feed.Select(h => (h.At, h.Page, h.Source, h.Device, h.Region, h.Step, h.NewSession)),
            state.GetProperty("feed").EnumerateArray().Select(h => (h.GetProperty("at").GetInt64(), h.GetProperty("page").GetString()!, h.GetProperty("source").GetString()!, h.GetProperty("device").GetString()!, h.GetProperty("region").GetString()!, h.GetProperty("step").GetString()!, h.GetProperty("newSession").GetBoolean())));

        // the gauges: three sessions, the active ones in the last 5 minutes, the session lengths from the gaps between a session's hits, the single-view sessions as bounces
        var bySession = sent.GroupBy(s => s.Session).ToList();
        var expectedDuration = bySession.Sum(g => (g.Max(x => x.At) - g.Min(x => x.At)) / 1000.0);
        Assert.Equal((int)Math.Round(expectedDuration / 3, MidpointRounding.AwayFromZero), state.GetProperty("avgSessionSec").GetInt32());
        Assert.Equal(Math.Round(bySession.Count(g => g.Count() == 1) / 3.0 * 1000, MidpointRounding.AwayFromZero) / 10, state.GetProperty("bounceRate").GetDouble());
        Assert.Equal(bySession.Count(g => now - g.Max(x => x.At) <= 300_000), state.GetProperty("active").GetInt32());
    }
}
