using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetLowStock;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.GetLowStock;

internal sealed class GetLowStockEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock/low", async (int? limit, ISender sender, CancellationToken ct) => (await sender.Send(new GetLowStockQuery(limit), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.StockView)
            .WithTags(InventoryTags.Stock)
            .WithSummary("الأصناف الفعّالة عند الحد الأدنى أو أقل بما فيها النافدة (stock.view): limit (50 افتراضياً، 200 كحد أعلى)، الأكثر نقصاً أولاً (qty/min)")
            .WithDescription("مصفوفة بنفس شكل صنف القائمة. تقرأ الفهرس الجزئي ix_stock_items_low.");
}
