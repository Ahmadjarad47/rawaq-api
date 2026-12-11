using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Messages.Queries.GetMessageById;

namespace Rawaq.Api.Endpoints.Messaging.Messages.GetMessageById;

internal sealed class GetMessageByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("messages/{id:guid}", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetMessageByIdQuery(id), ct)).ToETagResult(http.Response, m => m.Version))
            .RequireAuthorization()
            .WithTags(MessagingTags.Messages)
            .WithSummary("تفاصيل رسالة صادرة (customers.view أو صاحبها) + ETag")
            .WithDescription("فيها body (النص المرندر) وwaLink وattempts وlastError. 404 Message.NotFound، 403 Message.Forbidden.");
}
