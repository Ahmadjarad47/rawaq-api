using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicReviews;

namespace Rawaq.Api.Endpoints.Aftersales.Public.GetPublicReviews;

internal sealed class GetPublicReviewsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/reviews", async (int? limit, int? minRating, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPublicReviewsQuery(limit ?? GetPublicReviewsQuery.DefaultLimit, minRating), ct)).ToPublicCachedResult(http))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(AftersalesTags.PublicReviews)
            .WithSummary("آراء العملاء المنشورة للموقع (مجهول، public-read): الأحدث أولاً، limit 1..24 (الافتراضي 6)، minRating اختياري")
            .WithDescription("كل صف: displayName, rating, comment, city, family, submittedOn. بدون هاتف ولا رقم طلب ولا اسم كامل. ETag من المحتوى و304، ومكاش 10 دقايق يُبطله أي تغيير بالتقييمات.");
}
