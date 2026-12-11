using Mediator;
using Rawaq.Api.Endpoints.Sales.Orders.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.CreateOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.CreateOrder;

internal sealed class CreateOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders", async (OrderRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateOrderCommand(r.CustomerId, r.Site ?? string.Empty, r.DueDate, r.Notes, r.Items, r.ProjectId, r.Phase), ct))
                    .ToCreatedETagResult(response, o => o.Version, o => "/api/v1/orders/" + o.Id))
            .RequireAuthorization(Permissions.OrdersCreate)
            .WithTags(SalesTags.Orders)
            .WithSummary("إنشاء طلب (orders.create): pending بالمرحلة 0، الرقم ORD-YYYY-NNNNN، تاريخ الطلب اليوم بتوقيت الكويت، ونشاط order")
            .WithDescription("العميل نشط (422 Order.CustomerNotFound / CustomerInactive)، لكل بند منتج نشط ولونه من ألوانه (422 Order.ProductNotFound / ProductInactive / ColorNotOffered)، dueDate لا يسبق اليوم (422 Order.DueBeforeOrderDate)، projectId/phase اختياريان: مشروع نفس العميل (422 Order.ProjectCustomerMismatch / ProjectNotFound)، مشروع مغلق 409 Project.Closed، phase بدون مشروع 400 Order.PhaseWithoutProject، 1..100 بند والكمية عدد صحيح 1..10000 (400 بخطأ لكل حقل).");
}
