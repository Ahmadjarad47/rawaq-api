using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Public.Queries.GetPublicProducts;

namespace Rawaq.Api.Endpoints.Catalog.Public.GetPublicProducts;

internal sealed class GetPublicProductsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/products", async (string? type, string? family, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPublicProductsQuery(type, family), ct)).ToPublicCachedResult(http))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(CatalogTags.Public)
            .WithSummary("المنتجات الفعّالة (مجهول)، مرتّبة بالنوع ثم العائلة ثم السعر. type و family اختياريان")
            .WithDescription("ETag من المحتوى و304 مع If-None-Match. Cache-Control: public, max-age=60, stale-while-revalidate=600.");
}
