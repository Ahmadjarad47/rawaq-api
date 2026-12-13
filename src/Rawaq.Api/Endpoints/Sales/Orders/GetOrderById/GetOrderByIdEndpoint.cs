using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Queries.GetOrderById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.GetOrderById;

internal sealed class GetOrderByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetOrderByIdQuery(id), ct)).ToETagResult(response, o => o.Version))
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Orders)
            .WithSummary("طلب واحد مع البنود والدفعات (orders.view، ETag)")
            .WithDescription("حقول القائمة + notes, customerPhone, items[{id,lineNo,productId,productName,productNameEn,color,width,height,qty,unitPrice,lineTotal}], payments[{id,amount,paidOn,method,note,createdAt}], quote {id,no} أو null, project {id,no,name} أو null، phase, completedAt, cancelledAt.");
}
