using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Analytics.Hits.Queries.GetHits;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Analytics.Hits.GetHits;

internal sealed class GetHitsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("analytics/hits", async (DateOnly? day, string? after, int? limit, IClock clock, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetHitsQuery(day ?? clock.Today, after, limit), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(AnalyticsTags.Reports)
            .WithSummary("زيارات يوم (dashboard.view): day (اليوم افتراضياً) وafter وlimit حتى 200، الأحدث أولاً")
            .WithDescription("{ items:[{ id, at (ms), page, source, device, region, step, newSession, sessionId }], nextCursor, hasMore } بمفتاح (at, id) داخل قسم الشهر.");
}
