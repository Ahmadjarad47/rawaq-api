using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Rawaq.Infrastructure.Outbox;
using Rawaq.IntegrationTests.Infrastructure;
using StackExchange.Redis;

namespace Rawaq.IntegrationTests.Foundation;

/// <summary>S00.11 to S00.13: the outbox is written in the transaction, survives outages and restarts, and never double-publishes.</summary>
[Collection(ApiCollection.Name)]
public sealed class OutboxTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_save_writes_one_change_row_per_topic_and_id_with_the_new_version()
    {
        using var client = factory.ClientFor(Guid.NewGuid());
        var created = await client.PostAsJsonAsync("/api/v1/probe/items", new { name = "a", secret = "s" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var payload = await factory.ScalarAsync("SELECT payload::text FROM outbox.messages WHERE type = 'change'");
        var json = JsonDocument.Parse(payload).RootElement;

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
        Assert.Equal("products", json.GetProperty("topic").GetString());
        Assert.Equal(id, json.GetProperty("id").GetGuid());
        Assert.Equal("created", json.GetProperty("action").GetString());
        Assert.Equal(created.Headers.ETag!.Tag.Trim('"'), json.GetProperty("version").GetUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Many_changes_to_the_same_record_in_one_save_collapse_to_one_event()
    {
        using var client = factory.ClientFor(Guid.NewGuid());

        (await client.PostAsync("/api/v1/probe/items/bulk?count=10", null)).EnsureSuccessStatusCode();

        Assert.Equal(10, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
        Assert.Equal(10, await factory.CountAsync("SELECT count(DISTINCT payload->>'id') FROM outbox.messages"));
    }

    [Fact]
    public async Task S00_11_while_the_stream_is_down_rows_pile_up_and_writes_succeed_then_they_publish_when_it_is_back()
    {
        using var client = factory.ClientFor(Guid.NewGuid());
        factory.Publisher.Fail = true;

        for (var i = 0; i < 3; i++)
        {
            (await client.PostAsJsonAsync("/api/v1/probe/items", new { name = $"n{i}", secret = "s" })).EnsureSuccessStatusCode();
        }

        await factory.DrainOutboxAsync();
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE processed_at IS NULL AND attempts >= 1 AND error IS NOT NULL"));

        factory.Publisher.Fail = false;
        await factory.DrainOutboxAsync();

        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE processed_at IS NULL"));
        Assert.Equal(3, await StreamLengthAsync());
    }

    [Fact]
    public async Task S00_12_a_row_committed_before_any_publisher_ran_is_published_by_a_restarted_processor_and_replayed_to_a_subscriber()
    {
        var userId = Guid.NewGuid();
        using var client = factory.ClientFor(userId);

        // A marker event gives the subscriber a Last-Event-ID to resume from.
        (await client.PostAsJsonAsync("/api/v1/probe/items", new { name = "marker", secret = "s" })).EnsureSuccessStatusCode();
        await factory.DrainOutboxAsync();
        var marker = await LastStreamIdAsync();

        // The "crash": committed, but the publisher never got to it.
        var created = await client.PostAsJsonAsync("/api/v1/probe/items", new { name = "survivor", secret = "s" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE processed_at IS NULL"));

        // The restart: a new host whose OutboxProcessor picks the row up on its own.
        await using var restarted = factory.CreateHost(processorEnabled: true);
        using var restartedClient = factory.ClientFor(userId, restarted);
        await WaitUntilAsync(async () => await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE processed_at IS NULL") == 0);

        await using var subscriber = await SseClient.ConnectAsync(restartedClient, lastEventId: marker);
        var change = await subscriber.NextOfTypeAsync("change");

        Assert.Equal(id.ToString(), change.Json.GetProperty("id").GetString());
        Assert.Equal("created", change.Json.GetProperty("action").GetString());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE processed_at IS NOT NULL AND payload->>'id' = '" + id + "'"));
    }

    [Fact]
    public async Task A_running_processor_publishes_a_new_change_to_a_connected_subscriber_without_being_driven()
    {
        var userId = Guid.NewGuid();
        await using var host = factory.CreateHost(processorEnabled: true);
        using var onHost = factory.ClientFor(userId, host);
        using var writer = factory.ClientFor(userId);
        await using var subscriber = await SseClient.ConnectAsync(onHost);
        await subscriber.NextOfTypeAsync("ping");

        var created = await writer.PostAsJsonAsync("/api/v1/probe/items", new { name = "live", secret = "s" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

        var change = await subscriber.NextOfTypeAsync("change", TimeSpan.FromSeconds(5));

        Assert.Equal(id, change.Json.GetProperty("id").GetString());
    }

    [Fact]
    public async Task S00_13_two_processors_at_once_over_1000_rows_publish_each_row_exactly_once()
    {
        await using var other = factory.CreateHost();
        await factory.ExecuteAsync("""
            INSERT INTO outbox.messages (id, type, payload, occurred_at, attempts)
            SELECT gen_random_uuid(), 'change',
                   jsonb_build_object('topic', 'products', 'id', gen_random_uuid(), 'action', 'updated', 'version', 1, 'at', now()),
                   now(), 0
            FROM generate_series(1, 1000)
            """);

        await Task.WhenAll(factory.DrainOutboxAsync(), factory.DrainOutboxAsync(other));

        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE processed_at IS NULL"));
        Assert.Equal(1000, await StreamLengthAsync());
        var entries = await Redis().GetDatabase().StreamRangeAsync("rawaq:events", "-", "+");
        Assert.Equal(1000, entries.Select(e => e.Values.First(v => v.Name == "eid").Value.ToString()).Distinct().Count());
    }

    [Fact]
    public async Task The_cleanup_job_deletes_only_processed_rows_older_than_the_retention()
    {
        await factory.ExecuteAsync("""
            INSERT INTO outbox.messages (id, type, payload, occurred_at, processed_at, attempts) VALUES
              (gen_random_uuid(), 'change', '{}', now() - interval '10 days', now() - interval '10 days', 0),
              (gen_random_uuid(), 'change', '{}', now() - interval '1 day', now() - interval '1 day', 0),
              (gen_random_uuid(), 'change', '{}', now() - interval '10 days', NULL, 0)
            """);

        var deleted = await factory.Services.GetRequiredService<OutboxCleanupService>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, deleted);
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
    }

    private IConnectionMultiplexer Redis() => factory.Services.GetRequiredService<IConnectionMultiplexer>();

    private async Task<long> StreamLengthAsync() => await Redis().GetDatabase().StreamLengthAsync("rawaq:events");

    private async Task<string> LastStreamIdAsync() =>
        (await Redis().GetDatabase().StreamRangeAsync("rawaq:events", "-", "+", count: 1, messageOrder: Order.Descending))[0].Id.ToString();

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition was not met in time.");
            await Task.Delay(100);
        }
    }
}
