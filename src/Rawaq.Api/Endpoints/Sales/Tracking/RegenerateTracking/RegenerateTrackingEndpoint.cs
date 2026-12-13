using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Tracking.Commands.RegenerateTracking;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Tracking.RegenerateTracking;

internal sealed class RegenerateTrackingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/tracking/regenerate", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new RegenerateTrackingCommand(id, version), ct)).ToETagResult(http.Response, t => t.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Tracking)
            .WithSummary("رابط تتبّع جديد للطلب (orders.edit، If-Match بنسخة الطلب): الرابط القديم يتوقف فوراً")
            .WithDescription("200 { active: true, url, messages, version } + ETag الطلب الجديد. 428 بدون If-Match، 412 نسخة قديمة، 404 Order.NotFound.");
}
