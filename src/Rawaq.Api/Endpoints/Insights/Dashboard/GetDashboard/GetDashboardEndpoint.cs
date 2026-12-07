using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.Dashboard.Queries.GetDashboard;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Dashboard.GetDashboard;

internal sealed class GetDashboardEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/dashboard", async (HttpContext http, IClock clock, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetDashboardQuery(clock.Today), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(InsightsTags.Dashboard)
            .WithSummary("ملخص اللوحة (dashboard.view): الحالات والمراحل والإيراد والأنواع والربح والمتأخر والقريب والمخزون المنخفض")
            .WithDescription("{ statusCounts:{all,pending,inProgress,completed,cancelled,overdue}, stageCounts:[6], revenue:{sales,collected,outstanding,collectedPct}, revenueMonth:{sales,collected}, salesByType:[{type,value,pct}], profit:{revenue,cost,profit,marginPct,ordersCosted,ordersMissingCost}, overdue:{count,top:[{orderId,orderNo,customerName,dueDate,lateDays,due,stage}]}, dueSoon:{count,top:[…]}, lowStock:{count,out,top:[{id,name,qty,minQty,unit,level}]}, nextDue:{orderId,orderNo}|null }. ETag من المحتوى و304. مخزّن 60 ثانية.");
}
