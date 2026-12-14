using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>
/// R13 (spec 17): the daily task <c>tech-requests-cleanup</c> removes the idempotency keys older than 30 days (a phone replays its queue within hours, not weeks). At most <see cref="MaxPerRun"/> per run,
/// oldest first; the runner saves and commits.
/// </summary>
internal sealed class TechRequestsCleanupTask(IApplicationDbContext db, IClock clock) : IDailyTask
{
    public const string TaskCode = "tech-requests-cleanup";
    public const int MaxPerRun = 5000;

    public string Code => TaskCode;

    public LocalizedText Name => new("تنظيف مفاتيح إعادة تطبيق الفني", "Technician app replay keys clean-up");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var before = clock.UtcNow.AddDays(-TechOperations.KeepDays);
        var old = await db.TechRequests.Where(r => r.CreatedAt < before).OrderBy(r => r.CreatedAt).Take(MaxPerRun).ToListAsync(ct);
        db.TechRequests.RemoveRange(old);
        return new DailyTaskResult($"مفاتيح إعادة حُذفت: {old.Count}");
    }
}
