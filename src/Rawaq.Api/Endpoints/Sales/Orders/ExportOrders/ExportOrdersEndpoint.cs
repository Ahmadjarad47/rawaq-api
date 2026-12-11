using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Orders.Queries.ExportOrders;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.ExportOrders;

internal sealed class ExportOrdersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/export", async (
                string? status, bool? active, string? pay, int? stage, Guid? customerId, Guid? projectId, int? dueWithinDays, DateOnly? from, DateOnly? to, string? q, string? sort, string? format,
                ISender sender, CancellationToken ct) =>
                (await sender.Send(new ExportOrdersQuery(new OrderFilter(status, active, pay, stage, customerId, dueWithinDays, from, to, q, sort, projectId), format), ct)).ToExportResult())
            .RequireAuthorization(Permissions.OrdersExport)
            .WithTags(SalesTags.Orders)
            .WithSummary("تصدير الطلبات CSV أو Excel (format=xlsx) (orders.export) بنفس فلاتر وفرز القائمة، حد 50,000 صف")
            .WithDescription("الأعمدة: id,customer,site,status,stage,created,due,doors,total,paid,remaining. status هو statusKey (overdue للمتأخر)، والمبالغ بثلاث خانات.");
}
