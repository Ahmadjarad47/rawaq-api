using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Application.Features.Assistant.Usage.Common;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Usage.Queries.GetAssistantUsage;

/// <summary>One <c>GROUP BY</c> over the messages of the period, by the owner of the conversation.</summary>
internal sealed class GetAssistantUsageQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetAssistantUsageQuery, AssistantUsageResponse>
{
    public async ValueTask<Result<AssistantUsageResponse>> Handle(GetAssistantUsageQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var from = query.From ?? new DateOnly(today.Year, today.Month, 1);
        var to = query.To ?? today;
        var start = AssistantQuota.DayStart(from).ToUniversalTime();
        var end = AssistantQuota.DayStart(to.AddDays(1)).ToUniversalTime();

        var rows = await db.ConversationMessages.AsNoTracking()
            .Where(m => m.CreatedAt >= start && m.CreatedAt < end)
            .Join(db.Conversations, m => m.ConversationId, c => c.Id, (m, c) => new { c.UserId, m.Role, m.Status, m.InputTokens, m.OutputTokens, m.CacheReadTokens })
            .GroupBy(x => x.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Questions = g.Count(x => x.Role == MessageRole.User),
                Failed = g.Count(x => x.Role == MessageRole.Assistant && x.Status == MessageStatus.Failed),
                InputTokens = g.Sum(x => (long)x.InputTokens),
                OutputTokens = g.Sum(x => (long)x.OutputTokens),
                CacheReadTokens = g.Sum(x => (long)x.CacheReadTokens),
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.UserId).ToList();
        var names = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        var items = rows
            .Select(r => new AssistantUsageRow(r.UserId, names.GetValueOrDefault(r.UserId, "—"), r.Questions, r.InputTokens, r.OutputTokens, r.CacheReadTokens, r.Failed))
            .OrderByDescending(r => r.Questions)
            .ThenBy(r => r.UserName, StringComparer.Ordinal)
            .ToList();

        return new AssistantUsageResponse(
            from,
            to,
            items,
            new AssistantUsageRow(
                Guid.Empty,
                "المجموع",
                items.Sum(r => r.Questions),
                items.Sum(r => r.InputTokens),
                items.Sum(r => r.OutputTokens),
                items.Sum(r => r.CacheReadTokens),
                items.Sum(r => r.Failed)));
    }
}
