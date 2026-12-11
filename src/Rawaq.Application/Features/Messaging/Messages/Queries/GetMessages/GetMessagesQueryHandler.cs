using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Messaging.Messages.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Queries.GetMessages;

#pragma warning disable CA1304, CA1311, CA1862 // ToLower() must translate to SQL lower(...); the culture and StringComparison overloads do not.
internal sealed class GetMessagesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetMessagesQuery, PagedList<MessageListItem>>
{
    private static readonly TimeSpan Kuwait = TimeSpan.FromHours(3);

    public async ValueTask<Result<PagedList<MessageListItem>>> Handle(GetMessagesQuery query, CancellationToken cancellationToken)
    {
        var messages = db.OutboundMessages.AsNoTracking();
        if (!string.IsNullOrEmpty(query.Status) && Enum.TryParse<MessageStatus>(query.Status, true, out var status))
        {
            messages = messages.Where(m => m.Status == status);
        }

        if (!string.IsNullOrEmpty(query.Channel) && Enum.TryParse<MessageChannel>(query.Channel, true, out var channel))
        {
            messages = messages.Where(m => m.Channel == channel);
        }

        if (!string.IsNullOrEmpty(query.TemplateCode))
        {
            messages = messages.Where(m => m.TemplateCode == query.TemplateCode);
        }

        if (query.CustomerId is { } customerId)
        {
            messages = messages.Where(m => m.CustomerId == customerId);
        }

        if (!string.IsNullOrEmpty(query.SubjectType))
        {
            messages = messages.Where(m => m.SubjectType == query.SubjectType);
        }

        if (query.SubjectId is { } subjectId)
        {
            messages = messages.Where(m => m.SubjectId == subjectId);
        }

        if (query.From is { } from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), Kuwait);
            messages = messages.Where(m => m.QueuedAt >= start);
        }

        if (query.To is { } to)
        {
            var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), Kuwait);
            messages = messages.Where(m => m.QueuedAt < end);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var text = query.Q.Trim();
            var digits = PhoneKey.Digits(text);
            var lowered = text.ToLowerInvariant();
            messages = digits.Length >= 3
                ? messages.Where(m => m.ToName.ToLower().Contains(lowered) || (m.ToPhoneDigits != null && m.ToPhoneDigits.Contains(digits)))
                : messages.Where(m => m.ToName.ToLower().Contains(lowered));
        }

        var request = new PageRequest(query.Page, query.PageSize);
        var total = await messages.CountAsync(cancellationToken);
        var rows = await messages.OrderByDescending(m => m.QueuedAt).ThenByDescending(m => m.Id).Skip(request.Skip).Take(request.Take).ToListAsync(cancellationToken);
        var userIds = rows.Select(m => m.QueuedBy).OfType<Guid>().Distinct().ToList();
        var names = userIds.Count == 0 ? [] : await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        return new PagedList<MessageListItem>(
            [.. rows.Select(m => m.ToListItem(m.QueuedBy is { } id && names.TryGetValue(id, out var name) ? name : null))], Math.Max(query.Page, 1), request.Take, total);
    }
}
