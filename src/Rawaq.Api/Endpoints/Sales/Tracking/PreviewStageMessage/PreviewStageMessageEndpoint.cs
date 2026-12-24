using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Tracking.Queries.PreviewStageMessage;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Tracking.PreviewStageMessage;

internal sealed class PreviewStageMessageEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/{id:guid}/tracking/stage-message/{stage:int:range(0,5)}", async (Guid id, int stage, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                // The text holds the customer's secret link: never kept by a shared cache.
                http.Response.Headers.CacheControl = "private, no-store";
                return (await sender.Send(new PreviewStageMessageQuery(id, stage), ct)).ToHttpResult();
            })
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Tracking)
            .WithSummary("معاينة رسالة العميل قبل نقل الطلب لمرحلة (orders.edit)")
            .WithDescription("{ stage, status, sendByDefault, channel, toEmail, subject, body, html, holdMinutes }. لا ترسل شيئاً. 404 Order.NotFound.");
}
