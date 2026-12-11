using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Messages.Commands.MarkMessageSent;

namespace Rawaq.Api.Endpoints.Messaging.Messages.MarkMessageSent;

internal sealed class MarkMessageSentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("messages/{id:guid}/sent", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new MarkMessageSentCommand(id, version), ct)).ToETagResult(http.Response, m => m.Version))
            .RequireAuthorization()
            .WithTags(MessagingTags.Messages)
            .WithSummary("علّم رسالة «تم الإرسال» (صلاحية الموضوع أو customers.edit أو صاحبها، If-Match)")
            .WithDescription("200 + تفاصيل الرسالة + ETag. queued أو failed ← sent. 409 Message.InvalidTransition. 403 Message.Forbidden.");
}
