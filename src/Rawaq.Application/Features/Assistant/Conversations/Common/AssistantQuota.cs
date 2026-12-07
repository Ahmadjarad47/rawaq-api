using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Assistant;

namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>R7: the questions a user asked on a Kuwait day (UTC+3, no daylight saving), counted from the stored messages.</summary>
public static class AssistantQuota
{
    private static readonly TimeSpan KuwaitOffset = TimeSpan.FromHours(3);

    public static DateTimeOffset DayStart(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), KuwaitOffset);

    public static Task<int> UsedTodayAsync(IApplicationDbContext db, Guid userId, DateOnly today, CancellationToken cancellationToken)
    {
        var start = DayStart(today).ToUniversalTime();
        return db.ConversationMessages.AsNoTracking()
            .Where(m => m.Role == MessageRole.User && m.CreatedAt >= start)
            .Join(db.Conversations.Where(c => c.UserId == userId), m => m.ConversationId, c => c.Id, (m, _) => m.Id)
            .CountAsync(cancellationToken);
    }
}
