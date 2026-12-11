using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Notifications.Queries.GetUnreadCount;

namespace Rawaq.Api.Endpoints.Messaging.Notifications.GetUnreadCount;

internal sealed class GetUnreadCountEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("notifications/unread-count", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetUnreadCountQuery(), ct)).ToHttpResult())
            .RequireAuthorization()
            .WithTags(MessagingTags.Notifications)
            .WithSummary("عدّاد غير المقروء (أي مستخدم داخل)")
            .WithDescription("{ count } بسقف 99 (الواجهة بتكتب «99+»). مش مخزّن بالكاش.");
}
