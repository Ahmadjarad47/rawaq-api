using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.ReopenOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.ReopenOrder;

internal sealed class ReopenOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/reopen", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ReopenOrderCommand(id, version), ct)).ToETagResult(http.Response, o => o.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Orders)
            .WithSummary("إعادة فتح طلب ملغي (orders.edit، If-Match): الحالة من المرحلة (5 completed، فوق 0 in-progress، 0 pending). غير الملغي 409 Order.NotCancelled");
}
