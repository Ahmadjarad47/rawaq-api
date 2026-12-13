using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Notifications.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.Notifications.Queries.GetUnreadCount;

internal sealed class GetUnreadCountQueryHandler(IApplicationDbContext db, NotificationVisibility visibility) : IQueryHandler<GetUnreadCountQuery, UnreadCountResponse>
{
    public async ValueTask<Result<UnreadCountResponse>> Handle(GetUnreadCountQuery query, CancellationToken cancellationToken)
    {
        if (await visibility.ScopeAsync(cancellationToken) is not { } scope)
        {
            return Error.Unauthorized("Auth.Unauthorized", "سجّل الدخول أولاً.");
        }

        var userId = scope.UserId;
        var count = await visibility.Visible(db.Notifications.AsNoTracking(), scope)
            .Where(n => !db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId))
            .Take(100).CountAsync(cancellationToken);
        return new UnreadCountResponse(Math.Min(count, 99));
    }
}
