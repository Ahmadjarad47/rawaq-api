using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Events;
using Rawaq.IntegrationTests.Infrastructure;
using StackExchange.Redis;

namespace Rawaq.IntegrationTests.Foundation;

/// <summary>S00.14 to S00.19: permission-filtered live changes, replay after a disconnect, reset, tickets, ping and slow clients.</summary>
[Collection(ApiCollection.Name)]
public sealed class SseTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S00_14_a_subscriber_with_the_permission_gets_the_change_and_one_without_it_does_not()
    {
        var allowed = Guid.NewGuid();
        var denied = Guid.NewGuid();
        factory.Permissions.Grant(allowed, "customers.view");
        using var allowedClient = factory.ClientFor(allowed);
        using var deniedClient = factory.ClientFor(denied);
        await using var a = await SseClient.ConnectAsync(allowedClient);
        await using var b = await SseClient.ConnectAsync(deniedClient);

        var restricted = await allowedClient.PostAsJsonAsync("/api/v1/probe/restricted", new { name = "secret customer" });
        var restrictedId = (await restricted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        var open = await allowedClient.PostAsJsonAsync("/api/v1/probe/items", new { name = "product", secret = "s" });
        var openId = (await open.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await factory.DrainOutboxAsync();

        var forA = await a.ReadChangesAsync(2);
        var forB = await b.NextOfTypeAsync("change");

        Assert.Equal(["customers", "products"], forA.Select(m => m.Json.GetProperty("topic").GetString()));
        Assert.Equal(restrictedId, forA[0].Json.GetProperty("id").GetString());
        Assert.Equal("created", forA[0].Json.GetProperty("action").GetString());
        Assert.True(forA[0].Json.GetProperty("version").GetUInt32() > 0);
        Assert.Equal("products", forB.Json.GetProperty("topic").GetString());
        Assert.Equal(openId, forB.Json.GetProperty("id").GetString());
        Assert.Equal(open.Headers.ETag!.Tag.Trim('"'), forB.Json.GetProperty("version").GetUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.False(string.IsNullOrEmpty(forB.Json.GetProperty("eventId").GetString()));
        Assert.False(string.IsNullOrEmpty(forB.Id));
    }

    [Fact]
    public async Task S00_15_after_a_disconnect_five_changes_arrive_in_order_without_repeats_then_live_ones()
    {
        var userId = Guid.NewGuid();
        using var client = factory.ClientFor(userId);
        string lastSeen;
        await using (var first = await SseClient.ConnectAsync(client))
        {
            await CreateAsync(client, "before");
            await factory.DrainOutboxAsync();
            lastSeen = (await first.NextOfTypeAsync("change")).Id!;
        }

        var ids = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add(await CreateAsync(client, $"missed-{i}"));
        }

        await factory.DrainOutboxAsync();
        await using var resumed = await SseClient.ConnectAsync(client, lastSeen);
        var replayed = await resumed.ReadChangesAsync(5);
        var live = await CreateAsync(client, "live");
        await factory.DrainOutboxAsync();
        var next = await resumed.NextOfTypeAsync("change");

        Assert.Equal(ids, replayed.Select(m => m.Json.GetProperty("id").GetString()));
        Assert.Equal(replayed.Count, replayed.Select(m => m.Id).Distinct().Count());
        Assert.Equal(live, next.Json.GetProperty("id").GetString());
    }

    [Fact]
    public async Task S00_15_the_last_event_id_query_parameter_resumes_like_the_header()
    {
        using var client = factory.ClientFor(Guid.NewGuid());
        await CreateAsync(client, "one");
        await factory.DrainOutboxAsync();
        var marker = (await factory.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase()
            .StreamRangeAsync("rawaq:events", "-", "+", count: 1))[0].Id.ToString();
        var after = await CreateAsync(client, "two");
        await factory.DrainOutboxAsync();

        await using var resumed = await SseClient.ConnectAsync(client, marker, useQuery: true);
        var change = await resumed.NextOfTypeAsync("change");

        Assert.Equal(after, change.Json.GetProperty("id").GetString());
    }

    [Fact]
    public async Task S00_16_a_last_event_id_older_than_the_first_stream_entry_gets_reset()
    {
        using var client = factory.ClientFor(Guid.NewGuid());
        for (var i = 0; i < 5; i++)
        {
            await CreateAsync(client, $"e{i}");
        }

        await factory.DrainOutboxAsync();
        var redis = factory.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        var oldest = (await redis.StreamRangeAsync("rawaq:events", "-", "+", count: 1))[0].Id.ToString();
        await redis.StreamTrimAsync("rawaq:events", 2, useApproximateMaxLength: false);

        await using var stale = await SseClient.ConnectAsync(client, oldest);
        var reset = await stale.NextOfTypeAsync("reset");
        await using var malformed = await SseClient.ConnectAsync(client, "garbage");
        var reset2 = await malformed.NextOfTypeAsync("reset");

        Assert.Equal("{}", reset.Data);
        Assert.Equal("{}", reset2.Data);
    }

    [Fact]
    public async Task S00_17_a_ticket_works_once_expires_in_60_seconds_and_must_match_the_stream_scope()
    {
        using var client = factory.ClientFor(Guid.NewGuid());
        var issued = await client.PostAsJsonAsync("/api/v1/events/ticket", new { });
        var body = await issued.Content.ReadFromJsonAsync<JsonElement>();
        var ticket = body.GetProperty("ticket").GetString()!;
        Assert.Equal(60, body.GetProperty("expiresIn").GetInt32());

        var ttl = await factory.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyTimeToLiveAsync($"rawaq:v1:sse-ticket:{ticket}");
        Assert.InRange(ttl!.Value.TotalSeconds, 50, 60);

        using var anonymous = factory.CreateClient();
        var first = await anonymous.GetAsync($"/api/v1/events/stream?ticket={ticket}", HttpCompletionOption.ResponseHeadersRead);
        var again = await anonymous.GetAsync($"/api/v1/events/stream?ticket={ticket}", HttpCompletionOption.ResponseHeadersRead);
        var none = await anonymous.GetAsync("/api/v1/events/stream", HttpCompletionOption.ResponseHeadersRead);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("text/event-stream", first.Content.Headers.ContentType?.MediaType);
        first.Dispose();
        await AssertTicketInvalid(again);
        await AssertTicketInvalid(none);

        // Expired: the key is gone.
        var expiring = await SseClient.TicketAsync(client);
        await factory.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyDeleteAsync($"rawaq:v1:sse-ticket:{expiring}");
        await AssertTicketInvalid(await anonymous.GetAsync($"/api/v1/events/stream?ticket={expiring}"));

        // Wrong scope: an analytics ticket is refused by the events stream (and consumed).
        var wrongScope = await SseClient.TicketAsync(client, "analytics");
        await AssertTicketInvalid(await anonymous.GetAsync($"/api/v1/events/stream?ticket={wrongScope}"));
        await AssertTicketInvalid(await anonymous.GetAsync($"/api/v1/events/stream?ticket={wrongScope}"));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/events/ticket", new { scope = "nope" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v1/events/ticket", new { })).StatusCode);
    }

    [Fact]
    public async Task S00_18_a_silent_connection_gets_a_ping_with_the_streaming_headers_and_no_compression()
    {
        using var client = factory.ClientFor(Guid.NewGuid());
        await using var sse = await SseClient.ConnectAsync(client);

        var first = await sse.NextAsync();
        var ping = await sse.NextOfTypeAsync("ping", TimeSpan.FromSeconds(17));

        Assert.Equal("ping", first.Event);
        Assert.Equal("3000", first.Retry);
        Assert.Equal("{}", ping.Data);
        Assert.Contains("no-cache", sse.Response.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
        Assert.Equal("no", Assert.Single(sse.Response.Headers.GetValues("X-Accel-Buffering")));
        Assert.DoesNotContain(sse.Response.Content.Headers.ContentEncoding, e => e is "br" or "gzip");
    }

    [Fact]
    public async Task S00_19_a_client_that_does_not_read_loses_only_its_own_oldest_events_and_never_slows_others()
    {
        var userId = Guid.NewGuid();
        await using var small = factory.CreateHost(configure: b => b.UseSetting("Events:ClientBuffer", "4"));
        using var slowClient = factory.ClientFor(userId, small);
        await using var roomy = factory.CreateHost(configure: b => b.UseSetting("Events:ClientBuffer", "10000"));
        using var fastClient = factory.ClientFor(userId, roomy);
        await using var slow = await SseClient.ConnectAsync(slowClient);
        await using var fast = await SseClient.ConnectAsync(fastClient);

        using var writer = factory.ClientFor(userId);
        (await writer.PostAsync("/api/v1/probe/items/bulk?count=3000", null)).EnsureSuccessStatusCode();
        await factory.DrainOutboxAsync();

        var all = await fast.ReadChangesAsync(3000, TimeSpan.FromSeconds(30));
        var slowRead = new List<SseMessage>();
        try
        {
            while (true)
            {
                slowRead.Add(await slow.NextOfTypeAsync("change", TimeSpan.FromSeconds(2)));
            }
        }
        catch (TimeoutException)
        {
            // drained everything that was kept
        }

        Assert.Equal(3000, all.Select(m => m.Id).Distinct().Count());
        Assert.Equal(all[^1].Id, slowRead[^1].Id);
        Assert.True(slowRead.Count < all.Count, $"The slow client kept {slowRead.Count} of {all.Count}.");
    }

    [Fact]
    public void A_bounded_client_channel_drops_the_oldest_event_when_full()
    {
        var broker = factory.Services.GetRequiredService<EventStreamBroker>();
        using var client = broker.Subscribe(Guid.NewGuid(), null)!;
        var capacity = 256;

        for (var i = 0; i < capacity + 10; i++)
        {
            client.Channel.Writer.TryWrite(new StreamEvent($"1-{i}", "change", "products", "x", "updated", "1", "t", null, null, null, "e"));
        }

        var kept = new List<string>();
        while (client.Reader.TryRead(out var e))
        {
            kept.Add(e.Id);
        }

        Assert.Equal(capacity, kept.Count);
        Assert.Equal("1-10", kept[0]);
        Assert.Equal($"1-{capacity + 9}", kept[^1]);
    }

    [Fact]
    public async Task A_session_revoked_event_reaches_only_its_user_and_then_closes_the_connection()
    {
        var target = Guid.NewGuid();
        using var targetClient = factory.ClientFor(target);
        using var otherClient = factory.ClientFor(Guid.NewGuid());
        await using var victim = await SseClient.ConnectAsync(targetClient);
        await using var bystander = await SseClient.ConnectAsync(otherClient);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Rawaq.Infrastructure.Persistence.ApplicationDbContext>();
            var publisher = scope.ServiceProvider.GetRequiredService<Rawaq.Application.Abstractions.Events.IEventPublisher>();
            await db.InTransactionAsync(async ct =>
            {
                await publisher.PublishSessionRevokedAsync(target, null, ct);
                return Rawaq.Domain.Common.Result.Success();
            });
        }

        await factory.DrainOutboxAsync();
        var revoked = await victim.NextOfTypeAsync("session-revoked");

        Assert.Equal(JsonValueKind.Null, revoked.Json.GetProperty("sessionId").ValueKind);
        await Assert.ThrowsAsync<EndOfStreamException>(() => victim.NextAsync());
        await Assert.ThrowsAsync<TimeoutException>(() => bystander.NextOfTypeAsync("session-revoked", TimeSpan.FromSeconds(1)));
    }

    private static async Task AssertTicketInvalid(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Sse.TicketInvalid", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    private static async Task<string> CreateAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/probe/items", new { name, secret = "s" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }
}
