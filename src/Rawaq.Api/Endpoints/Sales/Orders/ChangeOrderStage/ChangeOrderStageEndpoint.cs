using Mediator;
using Rawaq.Api.Endpoints.Sales.Orders.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.ChangeOrderStage;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.ChangeOrderStage;

internal sealed class ChangeOrderStageEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("orders/{id:guid}/stage", async (Guid id, ChangeOrderStageRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ChangeOrderStageCommand(id, r.Stage, version, r.NotifyCustomer), ct)).ToETagResult(http.Response, o => o.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Orders)
            .WithSummary("نقل الطلب لمرحلة (orders.edit، If-Match): stage 0..5، 5 ← completed، 0 من completed ← pending، فوق 0 ← in-progress")
            .WithDescription("نفس المرحلة: 200 بدون تغيير. الملغي: 409 Order.Cancelled. نشاط stage. notifyCustomer: true ابعت رسالة المرحلة، false لا تبعت، بدونه حسب الإعدادات.");
}
