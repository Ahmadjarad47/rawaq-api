using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Messaging.Notifications.Common;

namespace Rawaq.Application.Features.Messaging.Notifications.Queries.GetNotifications;

/// <summary>R4: the notifications the caller may see (aimed at them or at a permission they hold now), newest first. <c>Unread</c> and <c>Kind</c> filter; the page size is at most 50. Not cached.</summary>
public sealed record GetNotificationsQuery(bool? Unread, string? Kind, int Page = 1, int PageSize = 20) : IQuery<PagedList<NotificationResponse>>
{
    public const int MaxPageSize = 50;
}
