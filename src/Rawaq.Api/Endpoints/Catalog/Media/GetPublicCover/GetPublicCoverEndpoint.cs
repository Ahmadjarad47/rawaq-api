using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Queries.GetPublicCover;

namespace Rawaq.Api.Endpoints.Catalog.Media.GetPublicCover;

internal sealed class GetPublicCoverEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/products/{slug}/cover.jpg", async (string slug, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPublicCoverQuery(slug), ct)).ToCoverResult(http))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(MediaTags.Media)
            .WithSummary("صورة المشاركة الثابتة للمنتج (مجهول): JPEG 1600 للغلاف الحالي، للـ og:image وschema.org")
            .WithDescription("Cache-Control: public, max-age=3600، ETag و304، نفس رؤوس الأمان. ما في غلاف أو المنتج معطّل: 404 Media.NotFound.");
}
