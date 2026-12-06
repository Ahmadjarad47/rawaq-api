using Rawaq.Application.Abstractions.Caching;
using ZiggyCreatures.Caching.Fusion;

namespace Rawaq.Infrastructure.Caching;

/// <summary><see cref="ICacheService"/> over FusionCache (L1 memory, L2 Redis, Redis backplane; tags for invalidation).</summary>
public sealed class FusionCacheService(IFusionCache cache) : ICacheService
{
    public async Task<T> GetOrSetAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        IReadOnlyCollection<string> tags,
        TimeSpan? duration = null,
        CancellationToken cancellationToken = default) =>
        await cache.GetOrSetAsync<T>(
            key,
            async (_, token) => await factory(token),
            options: Options(duration),
            tags: tags,
            token: cancellationToken);

    public async Task<T> GetOrSetConditionalAsync<T>(
        string key,
        Func<CancellationToken, Task<CacheResult<T>>> factory,
        IReadOnlyCollection<string> tags,
        TimeSpan? duration = null,
        CancellationToken cancellationToken = default) =>
        await cache.GetOrSetAsync<T>(
            key,
            async (context, token) =>
            {
                var result = await factory(token);
                if (!result.Store)
                {
                    // Not worth keeping: expire it immediately so the next call runs the factory again.
                    context.Options.Duration = TimeSpan.Zero;
                    context.Options.JitterMaxDuration = TimeSpan.Zero;
                    context.Options.SkipMemoryCacheWrite = true;
                    context.Options.SkipDistributedCacheWrite = true;
                    context.Options.SkipBackplaneNotifications = true;
                    context.Options.IsFailSafeEnabled = false;
                }

                return result.Value;
            },
            options: Options(duration),
            tags: tags,
            token: cancellationToken);

    public async Task RemoveByTagAsync(string tag, CancellationToken cancellationToken = default) =>
        await cache.RemoveByTagAsync(tag, token: cancellationToken);

    public async Task RemoveByTagAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default) =>
        await cache.RemoveByTagAsync(tags, token: cancellationToken);

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        await cache.RemoveAsync(key, token: cancellationToken);

    private FusionCacheEntryOptions Options(TimeSpan? duration) =>
        cache.CreateEntryOptions(options =>
        {
            if (duration is { } d)
            {
                options.Duration = d;
            }
        });
}
