using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>
/// R17 (spec 15): the daily task <c>files-cleanup</c>. (1) The live attachments whose owner is gone (a deleted job, ticket, survey, opening or quote) are soft-deleted; (2) the ones soft-deleted more than
/// 30 days ago lose their file and thumbnail in the store and their row (the audit log keeps the history). At most <see cref="MaxPerRun"/> of each per run, oldest first. The runner saves and commits;
/// a file removed before a rolled-back save is simply missing next time (a missing key is not an error).
/// </summary>
internal sealed class FilesCleanupTask(IApplicationDbContext db, IFileStore store, IClock clock) : IDailyTask
{
    public const string TaskCode = "files-cleanup";
    public const int MaxPerRun = 500;

    public string Code => TaskCode;

    public LocalizedText Name => new("تنظيف المرفقات المحذوفة", "Deleted attachments clean-up");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var orphans = await OwnerLookup.Orphans(db).OrderBy(a => a.CreatedAt).Take(MaxPerRun).ToListAsync(ct);
        foreach (var orphan in orphans)
        {
            orphan.Delete(now, null);
        }

        var before = now.AddDays(-Domain.Files.AttachmentLimits.PurgeAfterDays);
        var expired = await db.Attachments.Where(a => a.DeletedAt != null && a.DeletedAt < before).OrderBy(a => a.DeletedAt).Take(MaxPerRun).ToListAsync(ct);
        foreach (var attachment in expired)
        {
            await store.DeleteAsync(attachment.StorageKey, ct);
            if (attachment.ThumbnailKey is { } thumbnail)
            {
                await store.DeleteAsync(thumbnail, ct);
            }

            db.Attachments.Remove(attachment);
        }

        return new DailyTaskResult($"مرفقات بلا سجل: {orphans.Count}، ملفات حُذفت نهائياً: {expired.Count}");
    }
}
