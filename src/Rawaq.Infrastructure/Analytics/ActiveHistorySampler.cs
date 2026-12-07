using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Time;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// R12: every 2 seconds the instance that holds the Redis leader lock (<c>an:lock:sampler</c>, renewed on each sample, gone 5 seconds after the leader dies) pushes the number of
/// active sessions into the history list, so several instances never double the samples.
/// </summary>
public sealed partial class ActiveHistorySampler(IConnectionMultiplexer redis, IClock clock, ILogger<ActiveHistorySampler> logger) : BackgroundService
{
    private const int LockMilliseconds = 5000;

    private readonly string _owner = Guid.NewGuid().ToString("N");

    /// <summary>Takes or renews the lock and samples once; false when another instance leads.</summary>
    public async Task<bool> SampleAsync()
    {
        RedisKey[] keys = [AnalyticsRedisKeys.SamplerLock, AnalyticsRedisKeys.Active, AnalyticsRedisKeys.ActiveHistory];
        RedisValue[] values =
        [
            _owner,
            clock.UtcNow.ToUnixTimeMilliseconds(),
            LockMilliseconds,
            AnalyticsContract.ActiveWindowMilliseconds,
            AnalyticsContract.ActiveHistory,
        ];
        return (long)await AnalyticsScripts.Sample.RunAsync(redis.GetDatabase(), keys, values) >= 0;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(AnalyticsContract.PulseMilliseconds));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await SampleAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogFailed(logger, ex);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // stopping
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The active-history sample failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
