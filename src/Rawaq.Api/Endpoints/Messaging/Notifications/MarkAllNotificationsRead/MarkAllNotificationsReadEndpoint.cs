using Mediator;
using Microsoft.AspNetCore.Mvc;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Notifications.Commands.MarkAllNotificationsRead;

namespace Rawaq.Api.Endpoints.Messaging.Notifications.MarkAllNotificationsRead;

internal sealed class MarkAllNotificationsReadEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("notifications/read-all", async ([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] MarkAllNotificationsReadRequest? r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new MarkAllNotificationsReadCommand(r?.Before), ct)).ToHttpResult())
            .RequireAuthorization()
            .WithTags(MessagingTags.Notifications)
            .WithSummary("علّم كل تنبيهاتي مقروءة (أي مستخدم داخل)")
            .WithDescription("204. الجسم اختياري: { before } لتعليم ما أُنشئ حتى هذه اللحظة فقط.");
}
