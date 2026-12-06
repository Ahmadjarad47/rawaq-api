using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Caching;

namespace Rawaq.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Collects the cache tags of every tracked change (through the ChangeMap) and evicts them after the commit, never before.
/// A rollback drops the pending work. A failed eviction is logged and never fails the request.
/// </summary>
public sealed partial class CacheInvalidationInterceptor(
    ChangeMapRegistry registry,
    ICacheService cache,
    ILogger<CacheInvalidationInterceptor> logger) : AfterCommitInterceptor<string>
{
    protected override IEnumerable<string> Collect(DbContext context) =>
        ChangeCollector.Collect(context, registry).SelectMany(c => c.Tags).Distinct(StringComparer.Ordinal);

    protected override async Task RunAsync(DbContext context, IReadOnlyList<string> work, CancellationToken cancellationToken)
    {
        try
        {
            await cache.RemoveByTagAsync(work, cancellationToken);
        }
        catch (Exception ex)
        {
            LogInvalidationFailed(logger, ex, string.Join(",", work));
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cache invalidation failed for tags {Tags}; entries stay until they expire")]
    private static partial void LogInvalidationFailed(ILogger logger, Exception exception, string tags);
}
