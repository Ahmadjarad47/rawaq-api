using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.DeleteOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.DeleteOrder;

internal sealed class DeleteOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("orders/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteOrderCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersDelete)
            .WithTags(SalesTags.Orders)
            .WithSummary("حذف طلب (orders.delete، If-Match): ممنوع مع دفعات (409 Order.HasPayments) أو سجلات مرتبطة (409 Order.InUse + usage)")
            .WithDescription("الطلب المحوَّل من عرض: العرض يرجع contacted بدون order_id بنفس المعاملة.");
}
