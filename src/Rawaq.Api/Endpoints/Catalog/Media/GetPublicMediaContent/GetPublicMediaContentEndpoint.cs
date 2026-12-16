using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Queries.GetPublicMediaContent;

namespace Rawaq.Api.Endpoints.Catalog.Media.GetPublicMediaContent;

internal sealed class GetPublicMediaContentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/media/{id:guid}/{hash8}/{variant}", async (Guid id, string hash8, string variant, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPublicMediaContentQuery(id, hash8, variant), ct)).ToPublicMediaResult(http))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(MediaTags.Media)
            .WithSummary("ملف صورة أو مجسّم لمنتج فعّال (مجهول)، بالرابط اللي فيه أول 8 من بصمة المحتوى")
            .WithDescription("Cache-Control: public, max-age=31536000, immutable، ETag و304، nosniff وCSP sandbox وCORP same-origin، Content-Type من اسم المقاس؛ المجسّم model/gltf-binary مع Content-Disposition inline. أي حالة تانية (بصمة غلط، منتج معطّل، وسيط محذوف): 404 Media.NotFound.");
}
