using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Analytics.Daily.Queries.GetDailyStats;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Analytics.Reports.GetDailyStats;

internal sealed class GetDailyStatsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("analytics/daily", async (DateOnly? from, DateOnly? to, HttpContext http, IClock clock, ISender sender, CancellationToken ct) =>
            {
                var last = to ?? clock.Today;
                return (await sender.Send(new GetDailyStatsQuery(from ?? last.AddDays(-29), last), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl);
            })
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(AnalyticsTags.Reports)
            .WithSummary("الأيام الملخّصة ليلياً (dashboard.view): from وto (الأخير اليوم، والأول قبله بـ29 يوماً)، حتى 400 يوم")
            .WithDescription("[{ day, views, sessions, uniques, bounceRate, avgSessionSec, pages, sources, devices, regions, funnel, hourlyViews[24], hourlySessions[24] }] الأقدم أولاً. مخزّن 10 دقائق ويُبطله التلخيص الليلي.");
}
