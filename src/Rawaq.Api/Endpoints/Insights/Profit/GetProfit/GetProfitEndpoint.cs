using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.Profit.Queries.GetProfit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Profit.GetProfit;

internal sealed class GetProfitEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/profit", async (string? period, int? customerLimit, HttpContext http, IClock clock, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProfitQuery(period, customerLimit, clock.Today), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(InsightsTags.Accounting)
            .WithSummary("الأرباح (accounting.view): period = month | d30 | year | all (month افتراضياً) وcustomerLimit (1..50، 8 افتراضياً)")
            .WithDescription("{ period, from, stats:{revenue,cost,profit,marginPct,ordersCosted,ordersMissingCost}, byType:[{key,qty,revenue,cost,profit,marginPct}], byCustomer:[{key,customerName,…}] }. على تاريخ الطلب. فترة غير معروفة 400 Insights.InvalidPeriod. ETag و304. مخزّن دقيقتين.");
}
