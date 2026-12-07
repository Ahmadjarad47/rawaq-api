using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetReorderSuggestions;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.GetReorderSuggestions;

internal sealed class GetReorderSuggestionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("purchase-orders/suggestions", async (bool? includeBom, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetReorderSuggestionsQuery(includeBom ?? false), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.PurchasingView)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("اقتراحات إعادة الطلب مجمّعة حسب المورد (purchasing.view): includeBom=true يضيف عجز الطلبات الفعّالة حسب قوائم المواد")
            .WithDescription("[{ supplier, lines:[{itemId,itemName,unit,qty,unitCost,reason: low|bom}], total }] مرتبة بالمورد (المورد الفارغ للأصناف بلا مورد). الكمية max(2·min − qty, 0) (أو عجز BOM الأكبر) ناقص قيد الطلب، مقرّبة لأعلى. مخزّنة دقيقة.");
}
