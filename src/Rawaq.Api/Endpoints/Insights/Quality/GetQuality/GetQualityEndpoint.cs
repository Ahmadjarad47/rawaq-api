using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Insights.Quality.Queries.GetQuality;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Quality.GetQuality;

internal sealed class GetQualityEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/quality", async (DateOnly? from, DateOnly? to, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetQualityQuery(from, to), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.QualityView)
            .WithTags(InsightsTags.Quality)
            .WithSummary("مؤشرات الجودة وباريتو (quality.view): from وto اختياريان على تاريخ الفحص")
            .WithDescription("{ kpis:{total,firstPassYield,rejects,reworks,passes}, pareto:[{itemCode,ar,en,category,count,pct}] }. firstPassYield نسبة الطلبات التي نجح أول فحص لها. ETag و304. مخزّن دقيقتين.");
}
