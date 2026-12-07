using Mediator;
using Rawaq.Api.Endpoints.Inventory.PurchaseOrders.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.ApplyReorderSuggestions;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.ApplyReorderSuggestions;

internal sealed class ApplyReorderSuggestionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("purchase-orders/suggestions/apply", async (ApplySuggestionsRequest? r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ApplyReorderSuggestionsCommand(r?.IncludeBom ?? false), ct)).ToCreatedResult(_ => "/api/v1/purchase-orders"))
            .RequireAuthorization(Permissions.PurchasingCreate)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("تطبيق الاقتراحات (purchasing.create): يعيد الحساب على الخادم وينشئ مسودة لكل مورد بأرقام متتالية وتوريد متوقع بعد 7 أيام")
            .WithDescription("201 [PoResponse]. لا شيء للاقتراح ← 422 PurchaseOrder.NothingToSuggest (تطبيق ثانٍ فوراً: الكميات صارت قيد الطلب).");
}
