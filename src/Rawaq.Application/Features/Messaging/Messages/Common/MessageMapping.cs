using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Common;

internal static class MessageMapping
{
    public const int PreviewLength = 80;

    public static MessageListItem ToListItem(this OutboundMessage m, string? queuedByName) =>
        new(m.Id, m.TemplateCode, m.CustomerId, m.ToName, m.ToPhone, m.Channel, m.Status, m.Lang,
            m.Body.Length <= PreviewLength ? m.Body : m.Body[..PreviewLength] + "…", m.SubjectType, m.SubjectId, m.QueuedAt, queuedByName, m.SentAt, CustomerMessenger.WaLink(m), m.Version);

    public static async Task<MessageDetail> ToDetailAsync(this OutboundMessage m, IApplicationDbContext db, CancellationToken cancellationToken)
    {
        var ids = new[] { m.QueuedBy, m.SentBy }.OfType<Guid>().Distinct().ToList();
        var names = ids.Count == 0 ? [] : await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        string? NameOf(Guid? id) => id is { } key && names.TryGetValue(key, out var name) ? name : null;
        return new MessageDetail(
            m.Id, m.TemplateCode, m.CustomerId, m.ToName, m.ToPhone, m.ToEmail, m.Channel, m.Status, m.Lang, m.Body, m.EmailSubject, CustomerMessenger.WaLink(m), m.SubjectType, m.SubjectId,
            m.Attempts, m.LastError, m.QueuedAt, NameOf(m.QueuedBy), m.SentAt, NameOf(m.SentBy), m.Version, m.NextAttemptAt);
    }
}
