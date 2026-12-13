using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicReview;

namespace Rawaq.Api.Endpoints.Aftersales.Public.GetPublicReview;

internal sealed class GetPublicReviewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/reviews/{token}", async (string token, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                // The page shows the state of one customer's link, so it is never cached; it is not for search engines either.
                http.Response.Headers.CacheControl = "no-store";
                http.Response.Headers["X-Robots-Tag"] = "noindex";
                return (await sender.Send(new GetPublicReviewQuery(token), ct)).ToHttpResult();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(AftersalesTags.PublicReviews)
            .WithSummary("صفحة التقييم العامة (مجهول، public-read، no-store، noindex): state وcompanyName وdoorCount وinstalledOn")
            .WithDescription("state: open | submitted | expired. بعد الإرسال فيها rating وgoogleReviewUrl (نفسه لكل التقييمات). لا اسم عميل ولا هاتف ولا سعر ولا رقم طلب. رمز غير موجود أو رابط لم يُرسل بعد: 404 Review.NotFound.");
}
