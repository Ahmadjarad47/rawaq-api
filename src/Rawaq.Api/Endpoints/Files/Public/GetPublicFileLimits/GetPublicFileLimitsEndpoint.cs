using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Public.Queries.GetPublicFileLimits;

namespace Rawaq.Api.Endpoints.Files.Public.GetPublicFileLimits;

internal sealed class GetPublicFileLimitsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/files/limits", async (HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPublicFileLimitsQuery(), ct)).ToPublicCachedResult(http))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(FilesTags.Public)
            .WithSummary("حدود صور الزبون بالصفحات العامة (مجهول): { photoLimit, maxPhotoBytes, accept }")
            .WithDescription("photoLimit من الإعدادات (0 = متوقف)، maxPhotoBytes = 10MB، accept = image/jpeg, image/png, image/webp. كاش عام 60 ثانية مع ETag.");
}
