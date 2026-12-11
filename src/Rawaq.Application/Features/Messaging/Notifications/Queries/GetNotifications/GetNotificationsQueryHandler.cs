using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Notifications.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.Notifications.Queries.GetNotifications;

internal sealed class GetNotificationsQueryHandler(IApplicationDbContext db, NotificationVisibility visibility) : IQueryHandler<GetNotificationsQuery, PagedList<NotificationResponse>>
{
    public async ValueTask<Result<PagedList<NotificationResponse>>> Handle(GetNotificationsQuery query, CancellationToken cancellationToken)
    {
        if (await visibility.ScopeAsync(cancellationToken) is not { } scope)
        {
            return Error.Unauthorized("Auth.Unauthorized", "سجّل الدخول أولاً.");
        }

        var userId = scope.UserId;
        var rows = visibility.Visible(db.Notifications.AsNoTracking(), scope)
            .Select(n => new { Notification = n, Read = db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId) });
        if (query.Unread is true)
        {
            rows = rows.Where(r => !r.Read);
        }

        if (!string.IsNullOrEmpty(query.Kind))
        {
            rows = rows.Where(r => r.Notification.Kind == query.Kind);
        }

        var request = new PageRequest(query.Page, Math.Min(query.PageSize, GetNotificationsQuery.MaxPageSize));
        var total = await rows.CountAsync(cancellationToken);
        var items = await rows.OrderByDescending(r => r.Notification.CreatedAt).ThenByDescending(r => r.Notification.Id)
            .Skip(request.Skip).Take(request.Take).ToListAsync(cancellationToken);
        return new PagedList<NotificationResponse>([.. items.Select(r => NotificationResponse.From(r.Notification, r.Read))], Math.Max(query.Page, 1), request.Take, total);
    }
}
