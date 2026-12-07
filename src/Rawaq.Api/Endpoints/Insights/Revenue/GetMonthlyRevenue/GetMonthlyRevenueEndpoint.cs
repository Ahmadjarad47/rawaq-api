using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.Revenue.Queries.GetMonthlyRevenue;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Revenue.GetMonthlyRevenue;

internal sealed class GetMonthlyRevenueEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/revenue/monthly", async (int? months, string? end, HttpContext http, IClock clock, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetMonthlyRevenueQuery(months, end, clock.Today), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(InsightsTags.Revenue)
            .WithSummary("المبيعات والتحصيل الشهري (dashboard.view): months (1..36، 12 افتراضياً) وend بصيغة YYYY-MM (الشهر الحالي افتراضياً)")
            .WithDescription("[{ month:\"YYYY-MM\", sales, collected }] الأقدم أولاً، بلا أشهر ناقصة. المبيعات حسب شهر تاريخ الطلب (غير الملغى)، والتحصيل حسب شهر الدفعة. ETag من المحتوى و304. مخزّن 5 دقائق.");
}
