using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Inventory.StockItems.Queries.ExportStockItems;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.ExportStockItems;

internal sealed class ExportStockItemsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock/export", async (string? q, string? category, string? level, bool? active, string? supplier, string? sort, string? format, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ExportStockItemsQuery(new StockFilter(q, category, level, active, supplier, sort), format), ct)).ToExportResult())
            .RequireAuthorization(Permissions.StockExport)
            .WithTags(InventoryTags.Stock)
            .WithSummary("تصدير الأصناف CSV أو Excel (format=xlsx) (stock.export) بنفس فلاتر وفرز القائمة، حد 50,000 صف")
            .WithDescription("الأعمدة: name,category,unit,qty,min,level,cost,value,supplier,active (UTF-8 مع BOM).");
}
