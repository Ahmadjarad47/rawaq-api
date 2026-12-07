using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderSummary;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.GetPurchaseOrderSummary;

internal sealed class GetPurchaseOrderSummaryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("purchase-orders/summary", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetPurchaseOrderSummaryQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.PurchasingView)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("ملخص المشتريات (purchasing.view): openCount وopenValue (المسودة والمُرسل) وbyStatus { draft, sent, received, cancelled }")
            .WithDescription("مخزّن 5 دقائق ويُبطَل بأي تغيير على الأوامر.");
}
