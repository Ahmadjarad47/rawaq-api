using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Tracking.Queries.GetOrderTracking;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Tracking.GetOrderTracking;

internal sealed class GetOrderTrackingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/{id:guid}/tracking", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                // The link is a secret of the customer: never kept by a shared cache.
                http.Response.Headers.CacheControl = "private, no-store";
                return (await sender.Send(new GetOrderTrackingQuery(id), ct)).ToETagResult(http.Response, t => t.Version);
            })
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Tracking)
            .WithSummary("رابط تتبّع الطلب ورسائل التتبّع المرسلة (orders.view)")
            .WithDescription("{ active, url, messages:[{ id, templateCode, status, channel, queuedAt, sentAt }], version }؛ ETag = نسخة الطلب (لـ revoke/regenerate). url = null عندما يكون الرابط موقوفاً. 404 Order.NotFound.");
}
