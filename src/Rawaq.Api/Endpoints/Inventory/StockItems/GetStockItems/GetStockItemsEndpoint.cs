using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItems;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.GetStockItems;

internal sealed class GetStockItemsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock", async (
                string? q, string? category, string? level, bool? active, string? supplier, string? sort, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStockItemsQuery(new StockFilter(q, category, level, active, supplier, sort), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.StockView)
            .WithTags(InventoryTags.Stock)
            .WithSummary("قائمة أصناف المخزون (stock.view). q (الاسم أو المورد)، category (كود فئة)، level: ok|low|out، active، supplier، sort: name|qty|value (و - للتنازلي)، page وpageSize")
            .WithDescription("كل صنف: id, name, category, unit, qty, minQty, cost, active, supplier, materialKey, level, value, version. مخزّنة 5 دقائق (البحث q لا يُخزَّن).");
}
