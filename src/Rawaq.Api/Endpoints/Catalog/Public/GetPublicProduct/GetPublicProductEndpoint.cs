using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Public.Queries.GetPublicProduct;

namespace Rawaq.Api.Endpoints.Catalog.Public.GetPublicProduct;

internal sealed class GetPublicProductEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/products/{idOrSlug}", async (string idOrSlug, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPublicProductQuery(idOrSlug), ct)).ToPublicCachedResult(http))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(CatalogTags.Public)
            .WithSummary("منتج فعّال واحد بالمعرّف أو بالـ slug (مجهول). المعطّل أو غير الموجود: 404")
            .WithDescription("ETag من المحتوى و304 مع If-None-Match.");
}
