using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Public.Queries.GetPublicMasterData;

namespace Rawaq.Api.Endpoints.MasterData.Public.GetPublicMasterData;

internal sealed class GetPublicMasterDataEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/master-data", async (HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPublicMasterDataQuery(), ct)).ToPublicCachedResult(http))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(MasterDataTags.Public)
            .WithSummary("حزمة البيانات الأساسية (مجهول): القوائم التسعة (مفاتيحها kebab-case)، الإعدادات، المشاريع الفعّالة")
            .WithDescription("ETag من محتوى الحزمة، و304 مع If-None-Match. Cache-Control: public, max-age=60, stale-while-revalidate=600.");
}
