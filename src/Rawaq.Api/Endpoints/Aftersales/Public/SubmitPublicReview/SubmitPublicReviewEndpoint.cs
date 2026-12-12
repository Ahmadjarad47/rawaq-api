using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Public.Commands.SubmitPublicReview;

namespace Rawaq.Api.Endpoints.Aftersales.Public.SubmitPublicReview;

internal sealed class SubmitPublicReviewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("public/reviews/{token}", async (string token, SubmitPublicReviewRequest r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SubmitPublicReviewCommand(token, r.Rating, r.Comment, r.DisplayName, r.ConsentPublish), ct)).ToHttpResult())
            .AddEndpointFilter<BodySizeLimitFilter>()
            .AddEndpointFilter<HoneypotFilter>()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(BodySizeLimitFilter.MaxBytes))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicWrite)
            .WithTags(AftersalesTags.PublicReviews)
            .WithSummary("إرسال التقييم من الصفحة العامة (مجهول، public-write، 32KB): rating وcomment وdisplayName وconsentPublish وwebsite (فخ بوتات)")
            .WithDescription("200 { googleReviewUrl? } لكل تقييم بغض النظر عن النجوم (بدون review gating)، و204 للفخ. 400 Review.Invalid مع failedRules، 404 Review.NotFound، 409 Review.AlreadySubmitted، 410 Review.Expired. تقييم نجمتين أو أقل ينبّه الموظفين.");
}
