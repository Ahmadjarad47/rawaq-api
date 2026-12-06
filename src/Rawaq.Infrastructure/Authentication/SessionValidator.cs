using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>
/// Is the session behind an access token still alive? Read on every request from <c>auth:session:{sid}</c> (15 minutes, evicted
/// the moment the session row changes, through the ChangeMap tag <c>sessions:{sid}</c> and the backplane). Only an active session
/// is cached, so a revoked or unknown one is always re-checked against the database; the read is strict (never a stale answer).
/// </summary>
public sealed class SessionValidator(IServiceScopeFactory scopes, ICacheService cache, IClock clock)
{
    private static readonly TimeSpan EntryDuration = TimeSpan.FromMinutes(15);

    public async Task<bool> IsActiveAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
    {
        var owner = await cache.GetOrSetStrictAsync<Guid?>(
            $"auth:session:{sessionId}",
            async token =>
            {
                var active = await LoadOwnerAsync(sessionId, token);
                return new CacheResult<Guid?>(active, Store: active is not null);
            },
            [$"sessions:{sessionId}"],
            EntryDuration,
            cancellationToken);
        return owner == userId;
    }

    private async Task<Guid?> LoadOwnerAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Sessions.AsNoTracking()
            .Where(s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now)
            .Select(s => (Guid?)s.UserId)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
