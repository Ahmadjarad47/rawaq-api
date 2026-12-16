using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Infrastructure.Analytics;
using Rawaq.Infrastructure.Caching;
using Rawaq.Infrastructure.Outbox;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Events;

/// <summary>
/// One loop per instance: <c>XREAD BLOCK 2000 COUNT 500 STREAMS rawaq:events {lastId}</c> on a dedicated connection, fanning each
/// entry out to the clients allowed to see it (targeted <c>uid</c>, else the topic's permission). Also serves replay from the stream.
/// </summary>
public sealed partial class EventStreamBroker(
    EventStreamConnection streamConnection,
    IConnectionMultiplexer redis,
    IPermissionResolver permissions,
    AnalyticsBroker analytics,
    IOptions<EventsOptions> options,
    ILogger<EventStreamBroker> logger) : BackgroundService
{
    private const int MaxReplay = 1000;

    private readonly List<ClientSubscription> _clients = [];
    private readonly Lock _gate = new();

    public int ConnectionCount
    {
        get
        {
            lock (_gate)
            {
                return _clients.Count;
            }
        }
    }

    /// <summary>
    /// Registers a client. The oldest connection of the same user is closed beyond the per-user limit; null when this
    /// instance is full.
    /// </summary>
    public ClientSubscription? Subscribe(Guid userId, Guid? sessionId)
    {
        var settings = options.Value;
        lock (_gate)
        {
            if (_clients.Count >= settings.MaxConnectionsPerInstance)
            {
                return null;
            }

            var own = _clients.Where(c => c.UserId == userId).OrderBy(c => c.ConnectedAt).ToList();
            for (var i = 0; i <= own.Count - settings.MaxConnectionsPerUser; i++)
            {
                own[i].Channel.Writer.TryComplete();
            }

            var client = new ClientSubscription(userId, sessionId, settings.ClientBuffer, Remove);
            _clients.Add(client);
            return client;
        }
    }

    /// <summary>The events after <paramref name="lastEventId"/>, or a reset when they cannot be replayed.</summary>
    public async Task<ReplayBatch> ReplayAsync(string lastEventId, CancellationToken cancellationToken)
    {
        if (!StreamId.TryParse(lastEventId, out var last))
        {
            return new ReplayBatch(true, [], null);
        }

        var db = redis.GetDatabase();
        var key = options.Value.StreamKey;

        var first = await db.StreamRangeAsync(key, "-", "+", count: 1);
        if (first.Length == 0 || !StreamId.TryParse(first[0].Id, out var firstId) || firstId > last)
        {
            return new ReplayBatch(true, [], null);
        }

        var entries = await db.StreamRangeAsync(key, last.Next().ToString(), "+", count: MaxReplay + 1);
        if (entries.Length > MaxReplay)
        {
            return new ReplayBatch(true, [], null);
        }

        return new ReplayBatch(false, entries.Select(e => StreamEvent.From(e.Id!, e.Values)).ToList(), last);
    }

    /// <summary>Whether the client may receive the event (also used to filter a replay).</summary>
    public async ValueTask<bool> IsVisibleAsync(StreamEvent streamEvent, ClientSubscription client, CancellationToken cancellationToken)
    {
        if (streamEvent.TargetUserId is { } target)
        {
            return target == client.UserId;
        }

        return streamEvent.Permission is null
            || await permissions.HasPermissionAsync(client.UserId, streamEvent.Permission, cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastId = await InitialIdAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await streamConnection.Multiplexer.GetDatabase()
                    .ExecuteAsync("XREAD", "COUNT", "500", "BLOCK", "2000", "STREAMS", options.Value.StreamKey, lastId);
                if (result.IsNull)
                {
                    continue;
                }

                var events = Parse(result);
                if (events.Count == 0)
                {
                    continue;
                }

                lastId = events[^1].Id;
                await DispatchAsync(events, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogLoopFailed(logger, ex);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task<string> InitialIdAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var last = await redis.GetDatabase().ExecuteAsync("XREVRANGE", options.Value.StreamKey, "+", "-", "COUNT", "1");
                if (last.IsNull || ((RedisResult[])last!).Length == 0)
                {
                    return "0-0";
                }

                return (string)((RedisResult[])((RedisResult[])last!)[0]!)[0]!;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogLoopFailed(logger, ex);
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            }
        }

        return "0-0";
    }

    private static List<StreamEvent> Parse(RedisResult result)
    {
        var events = new List<StreamEvent>();
        foreach (var stream in (RedisResult[])result!)
        {
            var entries = (RedisResult[])((RedisResult[])stream!)[1]!;
            foreach (var entry in entries)
            {
                var parts = (RedisResult[])entry!;
                var flat = (RedisResult[])parts[1]!;
                var fields = new NameValueEntry[flat.Length / 2];
                for (var i = 0; i < fields.Length; i++)
                {
                    fields[i] = new NameValueEntry((string)flat[2 * i]!, (string)flat[(2 * i) + 1]!);
                }

                events.Add(StreamEvent.From((string)parts[0]!, fields));
            }
        }

        return events;
    }

    private async Task DispatchAsync(List<StreamEvent> events, CancellationToken cancellationToken)
    {
        // A revoked session also ends that user's live analytics streams on this instance, whether or not it has an event stream.
        foreach (var revoked in events.Where(e => e.Type == OutboxTypes.SessionRevoked && e.TargetUserId is not null))
        {
            analytics.CloseSessions(revoked.TargetUserId!.Value, sessionId => RevokesSession(revoked, sessionId));
        }

        ClientSubscription[] clients;
        lock (_gate)
        {
            clients = [.. _clients];
        }

        if (clients.Length == 0)
        {
            return;
        }

        foreach (var streamEvent in events)
        {
            // One permission lookup per user and event, however many tabs the user has open.
            var decisions = new Dictionary<Guid, bool>();
            foreach (var client in clients)
            {
                if (!decisions.TryGetValue(client.UserId, out var visible))
                {
                    visible = await IsVisibleAsync(streamEvent, client, cancellationToken);
                    decisions[client.UserId] = visible;
                }

                if (!visible)
                {
                    continue;
                }

                client.Channel.Writer.TryWrite(streamEvent);
                if (streamEvent.Type == OutboxTypes.SessionRevoked && RevokesSession(streamEvent, client.SessionId))
                {
                    // Close after the revocation notice has been written; the reader drains it first.
                    client.Channel.Writer.TryComplete();
                }
            }
        }
    }

    private static bool RevokesSession(StreamEvent streamEvent, Guid? sessionId)
    {
        if (streamEvent.Data is null)
        {
            return true;
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(streamEvent.Data);
            return !document.RootElement.TryGetProperty("sessionId", out var session)
                || session.ValueKind == System.Text.Json.JsonValueKind.Null
                || (Guid.TryParse(session.GetString(), out var id) && id == sessionId);
        }
        catch (System.Text.Json.JsonException)
        {
            return true;
        }
    }

    private void Remove(ClientSubscription client)
    {
        lock (_gate)
        {
            _clients.Remove(client);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Event stream loop failed; retrying")]
    private static partial void LogLoopFailed(ILogger logger, Exception exception);
}
