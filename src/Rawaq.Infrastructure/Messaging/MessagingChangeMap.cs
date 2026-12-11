using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Messaging;

namespace Rawaq.Infrastructure.Messaging;

/// <summary>
/// Part 18 topics (spec 18 section 2): an outbound message gives <c>messages</c> (customers.view), a template <c>message-templates</c> (its cache tag drops the cached templates).
/// Notifications are not mapped: <c>INotifier</c> writes its own targeted <c>notification</c> outbox event, and reads and job runs are not shown live.
/// </summary>
public sealed class MessagingChangeMap : ChangeMap
{
    public MessagingChangeMap()
    {
        Map<OutboundMessage>("messages", e => e.Id);
        Map<MessageTemplate>("message-templates", e => e.Id);
    }
}
