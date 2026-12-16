using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Auditing;

namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>
/// R7: the questions a user asked on a Kuwait day (UTC+3, no daylight saving). Counted from the stored questions, plus the answered questions whose chat
/// was deleted since: their <c>assistant.ask</c> audit rows stay (the audit log is never edited or deleted), so deleting a chat does not give the
/// questions back.
/// </summary>
public static class AssistantQuota
{
    /// <summary>The audit action of an answered question (one row per answer, entity id = the answer message).</summary>
    public const string AskAuditAction = "assistant.ask";

    private static readonly TimeSpan KuwaitOffset = TimeSpan.FromHours(3);

    public static DateTimeOffset DayStart(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), KuwaitOffset);

    public static async Task<int> UsedTodayAsync(IApplicationDbContext db, Guid userId, DateOnly today, CancellationToken cancellationToken)
    {
        var start = DayStart(today).ToUniversalTime();
        var stored = await db.ConversationMessages.AsNoTracking()
            .Where(m => m.Role == MessageRole.User && m.CreatedAt >= start)
            .Join(db.Conversations.Where(c => c.UserId == userId), m => m.ConversationId, c => c.Id, (m, _) => m.Id)
            .CountAsync(cancellationToken);
        var deleted = await db.AuditLog.AsNoTracking()
            .Where(a => a.ActorId == userId && a.At >= start && a.Action == AskAuditAction && a.Category == AuditLogEntry.DataCategory)
            .Where(a => !db.ConversationMessages.Any(m => m.Id == a.EntityId))
            .CountAsync(cancellationToken);
        return stored + deleted;
    }
}
