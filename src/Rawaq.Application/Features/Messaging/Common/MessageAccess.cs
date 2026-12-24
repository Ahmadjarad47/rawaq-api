using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>
/// R14 and spec 18 section 3: who may act on an outbound message. Reading the log needs <c>customers.view</c> (or being the one who queued it); marking sent, cancelling and retrying need the
/// permission of the message's subject, <c>customers.edit</c>, or (not for retry) being the one who queued it. There is no <c>messages</c> permission module.
/// </summary>
internal sealed class MessageAccess(IUserContext user, IAccessService access)
{
    public async Task<bool> CanViewAsync(OutboundMessage message, CancellationToken cancellationToken) =>
        message.QueuedBy == user.UserId && user.UserId is not null || await HasAsync(cancellationToken, Permissions.CustomersView, Permissions.CustomersEdit);

    public async Task<bool> CanActAsync(OutboundMessage message, bool ownerMay, CancellationToken cancellationToken)
    {
        if (ownerMay && user.UserId is not null && message.QueuedBy == user.UserId)
        {
            return true;
        }

        return await HasAsync(cancellationToken, [Permissions.CustomersEdit, .. SubjectPermissions(message.SubjectType)]);
    }

    /// <summary>The permissions that cover a subject type (the keys of parts that are not built yet simply never match).</summary>
    public static IReadOnlyList<string> SubjectPermissions(string? subjectType) => subjectType switch
    {
        "quote" or "quotes" => [Permissions.QuotesEdit],
        "order" or "orders" => [Permissions.OrdersEdit, "aftersales.create"],
        "service_ticket" => ["aftersales.create"],
        _ => [],
    };

    private async Task<bool> HasAsync(CancellationToken cancellationToken, params string[] keys)
    {
        if (user.UserId is not { } userId || await access.GetAsync(userId, cancellationToken) is not { } granted)
        {
            return false;
        }

        return keys.Any(granted.Has);
    }
}
