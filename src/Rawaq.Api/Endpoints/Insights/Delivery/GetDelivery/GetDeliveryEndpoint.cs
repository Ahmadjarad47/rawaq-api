using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.Delivery.Queries.GetDelivery;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Delivery.GetDelivery;

internal sealed class GetDeliveryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/delivery", async (DateOnly? date, HttpContext http, IClock clock, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetDeliveryQuery(date ?? clock.Today), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(InsightsTags.Delivery)
            .WithSummary("مؤشرات التوصيل (delivery.view): date (اليوم افتراضياً)")
            .WithDescription("{ today, week, failed, open, weekStart }. الأسبوع من الأحد إلى السبت الذي يحوي التاريخ، وopen يشمل planned وon-the-way. ETag و304. مخزّن 60 ثانية.");
}
