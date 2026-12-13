using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Tracking.Queries.GetPublicTracking;

namespace Rawaq.Api.Endpoints.Sales.Tracking.GetPublicTracking;

internal sealed class GetPublicTrackingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/track/{token}", async (string token, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                // One customer's live order: never in a shared cache, always revalidated (304 when nothing changed), never indexed.
                http.Response.Headers["X-Robots-Tag"] = "noindex";
                return (await sender.Send(new GetPublicTrackingQuery(token), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(SalesTags.PublicTracking)
            .WithSummary("صفحة تتبّع الطلب العامة (مجهول، public-read، private no-cache + ETag و304، noindex)")
            .WithDescription("رقم الطلب والاسم الأول وخط المراحل بالتواريخ والموعد الموعود والزيارة القادمة (اليوم والفترة واسم الفريق) وملخص الأبواب وحالة الدفع والمتبقي (حسب الإعداد) وبعد التركيب روابط الأبواب والتقييم وتواصل الشركة. لا اسم كامل ولا هاتف للعميل ولا موقع ولا أسعار. رمز غير صالح أو موقوف: 404 Tracking.NotFound.");
}
