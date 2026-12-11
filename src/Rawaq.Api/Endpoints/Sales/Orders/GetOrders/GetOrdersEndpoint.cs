using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.GetOrders;

internal sealed class GetOrdersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders", async (
                string? status, bool? active, string? pay, int? stage, Guid? customerId, Guid? projectId, int? dueWithinDays, DateOnly? from, DateOnly? to, string? q, string? sort, string? include,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetOrdersQuery(new OrderFilter(status, active, pay, stage, customerId, dueWithinDays, from, to, q, sort, projectId), page ?? 1, pageSize ?? 50, include), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Orders)
            .WithSummary("قائمة الطلبات (orders.view). status: all|pending|in-progress|completed|cancelled|overdue (متنافية)، active، pay: unpaid|partial|paid، stage 0..5، customerId، projectId (طلبات مشروع مقاول)، dueWithinDays 0..365، from وto (تاريخ الطلب)، q (الرقم والموقع واسم العميل)، sort: newest|due|amount، include: items,payments (قائمة بفواصل، قيمة غير معروفة 400) لإرجاع بنود ودفعات كل صف بنفس شكل التفاصيل بدون استعلام لكل طلب")
            .WithDescription("كل صف: id, no, customerId, customerName, projectId, phase, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items وpayments (null بدون include). مخزّن 5 دقائق (المفتاح فيه اليوم)، والبحث q لا يُخزَّن.");
}
