using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Infrastructure.Persistence.Interceptors;
using StackExchange.Redis;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Backplane.StackExchangeRedis;
using ZiggyCreatures.Caching.Fusion.Serialization.SystemTextJson;

namespace Rawaq.Infrastructure.Caching;

/// <summary>Redis connections and FusionCache: memory (L1) + Redis (L2) + Redis backplane, with the spec 00 section 4.2 defaults.</summary>
public static class CachingSetup
{
    public const string KeyPrefix = "rawaq:v1:";

    public static IServiceCollection AddRedisAndCaching(this IServiceCollection services, string redisConnection)
    {
        // A general connection for commands (tickets, XADD, health) and a second one that only the event broker uses
        // for the blocking XREAD: StackExchange.Redis cannot block on a shared connection.
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(RedisOptions(redisConnection, asyncTimeoutMs: 5000)));
        services.AddSingleton(_ => new EventStreamConnection(ConnectionMultiplexer.Connect(RedisOptions(redisConnection, asyncTimeoutMs: 10_000, resp2: true))));
        services.AddSingleton(_ => new AnalyticsStreamConnection(ConnectionMultiplexer.Connect(RedisOptions(redisConnection, asyncTimeoutMs: 10_000, resp2: true))));

        // L2 and the backplane each keep their own connection (pub/sub does not share well with a busy command connection).
        var cacheOptions = RedisOptions(redisConnection, asyncTimeoutMs: 5000);
        services.AddStackExchangeRedisCache(options => options.ConfigurationOptions = cacheOptions);

        services.AddFusionCache()
            .WithOptions(options =>
            {
                options.CacheKeyPrefix = KeyPrefix;
                options.BackplaneChannelPrefix = "rawaq";
                options.DefaultEntryOptions = DefaultEntryOptions();
                options.SerializationConfigIssuesLogLevel = Microsoft.Extensions.Logging.LogLevel.None;
            })
            .WithSerializer(new FusionCacheSystemTextJsonSerializer())
            .WithRegisteredDistributedCache()
            .WithStackExchangeRedisBackplane(options => options.ConfigurationOptions = cacheOptions);

        services.AddSingleton<ICacheService, FusionCacheService>();
        services.AddScoped<IAfterCommit, AfterCommit>();
        return services;
    }

    public static FusionCacheEntryOptions DefaultEntryOptions() => new()
    {
        Duration = TimeSpan.FromMinutes(5),

        // L1 is only a short-lived copy; the backplane evicts it at once on a write, this bounds a missed message.
        MemoryCacheDuration = TimeSpan.FromSeconds(30),

        IsFailSafeEnabled = true,
        FailSafeMaxDuration = TimeSpan.FromHours(2),
        FailSafeThrottleDuration = TimeSpan.FromSeconds(30),

        // No factory timeouts and no eager refresh: each lets the factory run on in the background after the caller has its
        // answer, and the factories here run on the request's scoped DbContext (query handlers). After the request that context
        // is disposed (ObjectDisposedException, "an exception occurred while iterating over the results of a query"); before it,
        // the request and the background factory would use one context at the same time.
        FactorySoftTimeout = Timeout.InfiniteTimeSpan,
        FactoryHardTimeout = Timeout.InfiniteTimeSpan,
        AllowTimedOutFactoryBackgroundCompletion = false,
        EagerRefreshThreshold = null,

        JitterMaxDuration = TimeSpan.FromSeconds(3),

        DistributedCacheSoftTimeout = TimeSpan.FromMilliseconds(50),
        DistributedCacheHardTimeout = TimeSpan.FromMilliseconds(500),
        AllowBackgroundDistributedCacheOperations = true,
        AllowBackgroundBackplaneOperations = true,
    };

    public static ConfigurationOptions RedisOptions(string connection, int asyncTimeoutMs, bool resp2 = false)
    {
        var options = ConfigurationOptions.Parse(connection);
        options.AbortOnConnectFail = false;
        options.AsyncTimeout = asyncTimeoutMs;
        options.ConnectTimeout = 3000;
        options.ClientName = "rawaq-api";
        if (resp2)
        {
            // The broker parses the raw XREAD reply as nested arrays; RESP3 would return a map.
            options.Protocol = RedisProtocol.Resp2;
        }

        return options;
    }
}
