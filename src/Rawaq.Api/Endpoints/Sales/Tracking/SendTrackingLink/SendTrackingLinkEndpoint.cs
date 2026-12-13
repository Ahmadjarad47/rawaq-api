using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Tracking.Commands.SendTrackingLink;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Tracking.SendTrackingLink;

internal sealed class SendTrackingLinkEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/tracking/send", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SendTrackingLinkCommand(id), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Tracking)
            .WithSummary("إرسال رابط التتبّع للعميل الآن (orders.edit): رسالة tracking-link بالطابور")
            .WithDescription("200 { messageId, channel, waLink, duplicate }؛ ضغطتان في اليوم نفسه للرابط نفسه = الرسالة نفسها (duplicate: true). 409: Tracking.OrderCancelled، Tracking.Disabled، Tracking.NoRecipient، Tracking.TemplateInactive؛ 422 Tracking.MessageTooLong.");
}
