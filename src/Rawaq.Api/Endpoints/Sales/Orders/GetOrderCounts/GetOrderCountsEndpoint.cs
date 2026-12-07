using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Queries.GetOrderCounts;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.GetOrderCounts;

internal sealed class GetOrderCountsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/counts", async (ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetOrderCountsQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Orders)
            .WithSummary("عدّادات الطلبات (orders.view): all, pending, inProgress, completed, cancelled, overdue (متنافية)، stages: [n0..n5] للطلبات النشطة فقط")
            .WithDescription("بدون فلاتر. مخزّن دقيقتين (المفتاح فيه اليوم).");
}
