using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Application.Features.Sales.Projects.Queries.GetProjects;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.GetProjects;

internal sealed class GetProjectsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("contract-projects", async (Guid? customerId, string? status, string? q, string? sort, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProjectsQuery(new ProjectFilter(customerId, status, q, sort), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Projects)
            .WithSummary("قائمة مشاريع المقاولين (orders.view). customerId، status: all|active|handed-over|closed، q (الاسم والرقم والموقع واسم العميل)، sort: newest|name|due، page وpageSize حتى 200")
            .WithDescription("كل صف: id, no, name, customerId, customerName, site, status, ordersCount, total, invoiced, paid, due, retentionHeld, expectedHandover, version. المجاميع من الطلبات غير الملغاة؛ المفوتر من اللي إلها رقم فاتورة؛ المحتجز = نسبة الحجز من المفوتر (صفر بعد الفك). مخزّن 5 دقائق، والبحث q لا يُخزَّن.");
}
