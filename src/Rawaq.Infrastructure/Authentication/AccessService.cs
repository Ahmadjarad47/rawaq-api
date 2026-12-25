using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Infrastructure.Persistence;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>
/// <see cref="IAccessService"/>: the user's permission bitmask, state and forced-password flag, cached as
/// <c>perm:g{generation}:{userId}</c> (10 minutes, tag <c>users:{id}</c> so any change to the user evicts it).
/// The generation is a Redis counter (<c>INCR</c>), itself cached and evicted through the backplane: bumping it makes every
/// entry unreachable at once, which is what a role change needs. Both reads are strict (an evicted value is never served).
/// Singleton: it reads through its own short-lived scope, so it also serves the SSE broker.
/// </summary>
public sealed partial class AccessService(
    IServiceScopeFactory scopes,
    ICacheService cache,
    IConnectionMultiplexer redis,
    ILogger<AccessService> logger) : IAccessService
{
    public const string GenerationCacheKey = "perm:gen";

    /// <summary>The raw Redis counter. Kept apart from the cache key above, which FusionCache stores under <c>rawaq:v1:</c>.</summary>
    public const string GenerationCounterKey = "rawaq:v1:counter:perm-generation";

    private static readonly TimeSpan EntryDuration = TimeSpan.FromMinutes(10);

    public async ValueTask<UserAccess?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var generation = await GetGenerationAsync(cancellationToken);
        return await cache.GetOrSetStrictAsync<UserAccess?>(
            $"perm:g{generation}:{userId}",
            async token =>
            {
                var access = await LoadAsync(userId, token);
                return new CacheResult<UserAccess?>(access, Store: access is not null);
            },
            [$"users:{userId}", "perm"],
            EntryDuration,
            cancellationToken);
    }

    public async Task<long> GetGenerationAsync(CancellationToken cancellationToken) =>
        await cache.GetOrSetStrictAsync(
            GenerationCacheKey,
            async _ => new CacheResult<long>(await ReadGenerationAsync()),
            ["perm-generation"],
            TimeSpan.FromMinutes(1),
            cancellationToken);

    public async Task BumpGenerationAsync(CancellationToken cancellationToken)
    {
        try
        {
            await redis.GetDatabase().StringIncrementAsync(GenerationCounterKey);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            // The counter could not move, so the old entries would stay reachable for up to 10 minutes: drop every one of them
            // by their shared tag instead (memory cache of this instance at least, and the backplane when it is reachable).
            LogGenerationBumpFailed(logger, ex);
            await cache.RemoveByTagAsync("perm", cancellationToken);
            return;
        }

        await cache.RemoveAsync(GenerationCacheKey, cancellationToken);
    }

    private async Task<long> ReadGenerationAsync()
    {
        try
        {
            var value = await redis.GetDatabase().StringGetAsync(GenerationCounterKey);
            return value.HasValue ? (long)value : 0L;
        }
        catch (RedisException ex)
        {
            LogGenerationUnavailable(logger, ex);
            return 0L;
        }
    }

    private async Task<UserAccess?> LoadAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.AsNoTracking()
            .Include(u => u.Role).ThenInclude(r => r.Permissions)
            .Include(u => u.Overrides)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        return user is null ? null : new UserAccess(user.Mask, user.Status, user.MustChangePassword, user.DeletedAt is not null, user.MfaMandatory && !user.MfaEnabled);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The permission generation counter is unavailable; using generation 0")]
    private static partial void LogGenerationUnavailable(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The permission generation bump failed; evicting every cached access entry by tag instead")]
    private static partial void LogGenerationBumpFailed(ILogger logger, Exception exception);
}
