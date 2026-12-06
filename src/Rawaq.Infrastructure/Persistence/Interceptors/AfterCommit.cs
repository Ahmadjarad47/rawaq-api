using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Caching;

namespace Rawaq.Infrastructure.Persistence.Interceptors;

/// <summary><see cref="IAfterCommit"/>: queues the work on the request's context; failures are logged, never thrown.</summary>
public sealed partial class AfterCommit(ApplicationDbContext db, ICacheService cache, ILogger<AfterCommit> logger) : IAfterCommit
{
    public void InvalidateTags(params string[] tags) => Run(() => cache.RemoveByTagAsync(tags));

    public void Run(Func<Task> work) => db.RunAfterCommit(async () =>
    {
        try
        {
            await work();
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex);
        }
    });

    [LoggerMessage(Level = LogLevel.Warning, Message = "An after-commit side effect failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
