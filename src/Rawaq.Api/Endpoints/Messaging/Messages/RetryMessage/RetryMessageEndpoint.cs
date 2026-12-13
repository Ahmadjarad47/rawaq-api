using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Messages.Commands.RetryMessage;

namespace Rawaq.Api.Endpoints.Messaging.Messages.RetryMessage;

internal sealed class RetryMessageEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("messages/{id:guid}/retry", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new RetryMessageCommand(id, version), ct)).ToETagResult(http.Response, m => m.Version))
            .RequireAuthorization()
            .WithTags(MessagingTags.Messages)
            .WithSummary("أعد محاولة رسالة فاشلة (صلاحية الموضوع أو customers.edit، If-Match)")
            .WithDescription("200 + تفاصيل الرسالة + ETag. failed ← queued. صاحب الرسالة وحده ما بيكفي. 409 Message.InvalidTransition.");
}
