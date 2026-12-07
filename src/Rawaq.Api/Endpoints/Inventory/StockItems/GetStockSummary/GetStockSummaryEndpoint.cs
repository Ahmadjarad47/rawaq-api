using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockSummary;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.GetStockSummary;

internal sealed class GetStockSummaryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock/summary", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetStockSummaryQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.StockView)
            .WithTags(InventoryTags.Stock)
            .WithSummary("ملخص المخزون (stock.view): count (كل الأصناف)، value (مجموع الكمية × التكلفة بـ SQL)، low وout (الأصناف الفعّالة المنخفضة أو النافدة)")
            .WithDescription("مخزّن 5 دقائق ويُبطَل بأي حركة أو تعديل صنف.");
}
