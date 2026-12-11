using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Notifications.Commands.MarkNotificationRead;

namespace Rawaq.Api.Endpoints.Messaging.Notifications.MarkNotificationRead;

internal sealed class MarkNotificationReadEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("notifications/{id:guid}/read", async (Guid id, ISender sender, CancellationToken ct) => (await sender.Send(new MarkNotificationReadCommand(id), ct)).ToHttpResult())
            .RequireAuthorization()
            .WithTags(MessagingTags.Notifications)
            .WithSummary("علّم تنبيه مقروءاً (أي مستخدم داخل)")
            .WithDescription("204. تنبيه مش ظاهر للمستخدم ← 404 Notification.NotFound. التعليم مرتين عادي.");
}
