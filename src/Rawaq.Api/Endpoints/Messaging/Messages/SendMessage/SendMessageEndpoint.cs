using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Messages.Commands.SendMessage;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.Messages.SendMessage;

internal sealed class SendMessageEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("messages", async (SendMessageRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SendMessageCommand(r.TemplateCode, r.CustomerId, r.To?.Name, r.To?.Phone, r.To?.Email, r.Lang, r.Vars, r.Channel, r.SubjectType, r.SubjectId, r.EmailSubject), ct))
                .ToCreatedETagResult(http.Response, m => m.Version, m => $"/api/v1/messages/{m.Id}"))
            .RequireAuthorization(Permissions.CustomersEdit)
            .WithTags(MessagingTags.Messages)
            .WithSummary("ابعت رسالة لعميل بقالب (customers.edit)")
            .WithDescription("201 { id, channel, status, waLink, body, version }. القناة الافتراضية manual: رابط wa.me جاهز. أخطاء: 404 MessageTemplate.NotFound، 422 Message.InvalidPhone، 409 Message.TemplateInactive، 422 Message.TooLong.");
}
