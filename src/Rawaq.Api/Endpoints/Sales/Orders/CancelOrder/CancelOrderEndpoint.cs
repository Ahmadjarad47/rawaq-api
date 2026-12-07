using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.CancelOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.CancelOrder;

internal sealed class CancelOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/cancel", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new CancelOrderCommand(id, version), ct)).ToETagResult(http.Response, o => o.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Orders)
            .WithSummary("إلغاء طلب (orders.edit، If-Match): المرحلة والبيانات تبقى. الملغي من قبل 409 Order.AlreadyCancelled");
}
