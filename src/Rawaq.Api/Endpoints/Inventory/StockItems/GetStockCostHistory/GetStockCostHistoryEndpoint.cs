using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockCostHistory;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.GetStockCostHistory;

internal sealed class GetStockCostHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock/{id:guid}/cost-history", async (Guid id, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStockCostHistoryQuery(id, page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(InventoryTags.Stock)
            .WithSummary("تاريخ سعر المادة (accounting.view): الأحدث أول. صنف غير موجود 404 StockItem.NotFound")
            .WithDescription("{ items:[{ oldCost, newCost, changePct, source (manual|po-receive|import), sourceRef (رقم أمر الشراء), changedAt, changedByName }], page, pageSize, total }. بيُكتب سطر عند كل تغيير فعلي للتكلفة (تعديل الصنف أو استلام أمر شراء).");
}
