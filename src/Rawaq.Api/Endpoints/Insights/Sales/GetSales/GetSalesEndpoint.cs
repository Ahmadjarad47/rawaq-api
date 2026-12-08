using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Insights.Sales.Queries.GetSales;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Sales.GetSales;

internal sealed class GetSalesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/sales", async (DateOnly from, DateOnly to, string? groupBy, int? limit, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSalesQuery(from, to, groupBy, limit), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(InsightsTags.Revenue)
            .WithSummary("المبيعات والتحصيل لأي فترة (dashboard.view): from وto (yyyy-MM-dd، حتى 731 يوماً) وgroupBy = day | week | month | door-type | product | customer (month افتراضياً) وlimit (1..50، 10 افتراضياً)")
            .WithDescription("{ from, to, groupBy, totals:{sales, collected, orders, doors}, rows:[{key, label, sales, collected, orders, doors, qty}] }. المبيعات حسب تاريخ الطلب والتحصيل حسب تاريخ الدفعة، الملغى خارج. الأسبوع يبدأ الأحد؛ اليومي حتى 92 يوماً. 400 Insights.InvalidRange / InvalidGroupBy / DailyRangeTooLong. ETag و304.");
}
