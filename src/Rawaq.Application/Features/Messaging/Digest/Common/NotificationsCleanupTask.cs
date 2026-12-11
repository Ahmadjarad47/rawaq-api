using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>R5: deletes the notifications past their expiry, read or not (their read marks go with them by the foreign key).</summary>
internal sealed class NotificationsCleanupTask(IApplicationDbContext db, IClock clock) : IDailyTask
{
    public const string TaskCode = "notifications-cleanup";

    public string Code => TaskCode;

    public LocalizedText Name => new("تنظيف التنبيهات المنتهية", "Expired notifications cleanup");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var deleted = await db.Notifications.Where(n => n.ExpiresAt < now).ExecuteDeleteAsync(ct);
        return new DailyTaskResult($"حُذف {deleted} تنبيه");
    }
}
