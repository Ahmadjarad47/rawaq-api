using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviewSummary;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.Reviews.GetReviewSummary;

internal sealed class GetReviewSummaryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("reviews/summary", async (DateOnly? from, DateOnly? to, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetReviewSummaryQuery(from, to), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.Reviews)
            .WithSummary("ملخص التقييمات (aftersales.view): العدد والمتوسط وتوزيع النجوم ونسبة الرد وتقييم كل فريق")
            .WithDescription("{ count, average, distribution:[n1..n5], responseRate (0..1), byTeam:[{teamId, name, count, average}] }. from وto بيوم الإرسال (الكويت). المخفية محسوبة. ما في متوسط عام بالموقع.");
}
