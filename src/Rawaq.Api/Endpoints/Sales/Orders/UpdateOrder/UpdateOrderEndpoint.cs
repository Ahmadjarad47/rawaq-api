using Mediator;
using Rawaq.Api.Endpoints.Sales.Orders.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.UpdateOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.UpdateOrder;

internal sealed class UpdateOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("orders/{id:guid}", async (Guid id, OrderRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateOrderCommand(id, r.CustomerId, r.Site ?? string.Empty, r.DueDate, r.Notes, r.Items, version, r.ProjectId, r.Phase), ct))
                        .ToETagResult(http.Response, o => o.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Orders)
            .WithSummary("تعديل طلب (orders.edit، If-Match): يحافظ على الرقم والدفعات والمرحلة والحالة")
            .WithDescription("بند بـ id يتحدّث، والغائب ينحذف، وبدون id ينضاف (422 Order.ItemNotFound لمعرّف غريب). الملغي 409 Order.Cancelled، وإجمالي أقل من المدفوع 422 Order.TotalBelowPaid.");
}
