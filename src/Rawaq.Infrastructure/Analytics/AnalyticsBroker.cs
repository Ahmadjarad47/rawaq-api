using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Infrastructure.Caching;
using Rawaq.Infrastructure.Events;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// R13: one loop per instance, <c>XREAD BLOCK 5000 STREAMS rawaq:analytics {last}</c> on a dedicated connection, turning each entry into a <c>hit</c> frame for every connected
/// client. The source is Redis, so a visit recorded by any instance reaches the clients of all of them. Also the registry of the clients (R17: three streams per user, the oldest is closed).
/// </summary>
public sealed partial class AnalyticsBroker(
    AnalyticsStreamConnection streamConnection,
    IConnectionMultiplexer redis,
    IOptions<AnalyticsOptions> options,
    ILogger<AnalyticsBroker> logger) : BackgroundService
{
    private readonly List<AnalyticsClient> _clients = [];
    private readonly Lock _gate = new();

    public int ClientCount
    {
        get
        {
            lock (_gate)
            {
                return _clients.Count;
            }
        }
    }

    /// <summary>The frames waiting in the fullest client buffer (tests of the slow-client rule).</summary>
    public int MaxPending
    {
        get
        {
            lock (_gate)
            {
                return _clients.Count == 0 ? 0 : _clients.Max(c => c.Pending);
            }
        }
    }

    /// <summary>Registers a client; null when this instance is full. The oldest streams of the same user beyond the limit are closed.</summary>
    public AnalyticsClient? Subscribe(Guid userId, Guid? sessionId)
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

            var client = new AnalyticsClient(userId, sessionId, settings.ClientBuffer, Remove);
            _clients.Add(client);
            return client;
        }
    }

    /// <summary>
    /// Closes the streams of <paramref name="userId"/> whose session <paramref name="revokes"/> matches (a session-revoked event, as
    /// the event stream does): the reader ends and the client must sign in again to get a new ticket.
    /// </summary>
    public void CloseSessions(Guid userId, Func<Guid?, bool> revokes)
    {
        lock (_gate)
        {
            foreach (var client in _clients.Where(c => c.UserId == userId && revokes(c.SessionId)))
            {
                client.Channel.Writer.TryComplete();
            }
        }
    }

    /// <summary>Sends a frame to every client (a full client buffer drops its oldest frame).</summary>
    public void Broadcast(AnalyticsFrame frame)
    {
        AnalyticsClient[] clients;
        lock (_gate)
        {
            clients = [.. _clients];
        }

        foreach (var client in clients)
        {
            client.Channel.Writer.TryWrite(frame);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastId = await InitialIdAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await streamConnection.Multiplexer.GetDatabase()
                    .ExecuteAsync("XREAD", "COUNT", "500", "BLOCK", "5000", "STREAMS", AnalyticsRedisKeys.Stream, lastId);
                if (result.IsNull)
                {
                    continue;
                }

                foreach (var stream in (RedisResult[])result!)
                {
                    foreach (var entry in (RedisResult[])((RedisResult[])stream!)[1]!)
                    {
                        var parts = (RedisResult[])entry!;
                        var id = (string)parts[0]!;
                        lastId = id;
                        var flat = (RedisResult[])parts[1]!;
                        for (var i = 0; i + 1 < flat.Length; i += 2)
                        {
                            if ((string?)flat[i] == "h" && StreamId.TryParse(id, out var streamId))
                            {
                                Broadcast(new AnalyticsFrame("event: hit\ndata: " + (string)flat[i + 1]! + "\n\n", streamId));
                            }
                        }
                    }
                }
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
                var last = await redis.GetDatabase().StreamRangeAsync(AnalyticsRedisKeys.Stream, "-", "+", count: 1, messageOrder: Order.Descending);
                return last.Length == 0 ? "0-0" : last[0].Id.ToString();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogLoopFailed(logger, ex);
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            }
        }

        return "0-0";
    }

    private void Remove(AnalyticsClient client)
    {
        lock (_gate)
        {
            _clients.Remove(client);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The analytics stream loop failed; retrying")]
    private static partial void LogLoopFailed(ILogger logger, Exception exception);
}
