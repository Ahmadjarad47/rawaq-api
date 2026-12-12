using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.TeamPerformance.Queries.GetTeamJobs;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.TeamPerformance.GetTeamJobs;

internal sealed class GetTeamJobsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/teams/{teamId:guid}/jobs", async (Guid teamId, DateOnly? from, DateOnly? to, int? page, int? pageSize, IClock clock, ISender sender, CancellationToken ct) =>
            {
                var today = clock.Today;
                return (await sender.Send(new GetTeamJobsQuery(teamId, from ?? new DateOnly(today.Year, today.Month, 1), to ?? today, page ?? 1, pageSize ?? 50), ct)).ToHttpResult();
            })
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(InsightsTags.Delivery)
            .WithSummary("مهمات فريق في الفترة (delivery.view): from وto (الشهر حتى اليوم افتراضياً)، page وpageSize (حتى 200)")
            .WithDescription("{ items:[{ jobId, orderId, orderNo, customerName, teamId, teamName, kind, firstJobDate, jobDate, completedAt, status, onTime, rescheduleCount, failCount }], page, pageSize, total }. المهمات المنجزة بالفترة أو التي انحطّت لأول مرة فيها، الأحدث أولاً. onTime للمنجزة فقط. 404 Team.NotFound، 400 Report.RangeInvalid.");
}
