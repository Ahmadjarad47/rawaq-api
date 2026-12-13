using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Tracking.Commands.RevokeTracking;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Tracking.RevokeTracking;

internal sealed class RevokeTrackingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/tracking/revoke", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new RevokeTrackingCommand(id, version), ct)).ToETagResult(http.Response, t => t.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Tracking)
            .WithSummary("إيقاف رابط تتبّع الطلب (orders.edit، If-Match بنسخة الطلب)")
            .WithDescription("200 { active: false, url: null, messages, version } + ETag. بعدها الصفحة العامة والبحث يردّان 404، ولا تُرسل رسائل تتبّع تلقائية.");
}
