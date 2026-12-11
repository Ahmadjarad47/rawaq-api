using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Messages.Commands.CancelMessage;

namespace Rawaq.Api.Endpoints.Messaging.Messages.CancelMessage;

internal sealed class CancelMessageEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("messages/{id:guid}/cancel", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new CancelMessageCommand(id, version), ct)).ToETagResult(http.Response, m => m.Version))
            .RequireAuthorization()
            .WithTags(MessagingTags.Messages)
            .WithSummary("ألغِ رسالة (نفس الصلاحيات، If-Match)")
            .WithDescription("200 + تفاصيل الرسالة + ETag. queued ← cancelled. 409 Message.InvalidTransition.");
}
