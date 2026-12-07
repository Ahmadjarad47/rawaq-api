using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrders;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.GetPurchaseOrders;

internal sealed class GetPurchaseOrdersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("purchase-orders", async (string? status, string? supplier, string? q, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPurchaseOrdersQuery(status, supplier, q, page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.PurchasingView)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("قائمة أوامر الشراء (purchasing.view): status: draft|sent|received|cancelled، supplier، q (الرقم أو المورد)، page وpageSize. الأحدث أولاً")
            .WithDescription("كل صف: id, no, supplier, date, expectedDate, status, total, lineCount, version. مخزّنة 5 دقائق (البحث q لا يُخزَّن).");
}
