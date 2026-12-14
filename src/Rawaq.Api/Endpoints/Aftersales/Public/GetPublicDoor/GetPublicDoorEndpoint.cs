using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicDoor;

namespace Rawaq.Api.Endpoints.Aftersales.Public.GetPublicDoor;

internal sealed class GetPublicDoorEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/doors/{token}", async (string token, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                // The page shows the live ticket, so it is never cached; it is not for search engines either.
                http.Response.Headers.CacheControl = "no-store";
                http.Response.Headers["X-Robots-Tag"] = "noindex";
                return (await sender.Send(new GetPublicDoorQuery(token), ct)).ToHttpResult();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(AftersalesTags.PublicDoors)
            .WithSummary("صفحة الباب العامة (مجهول، public-read، no-store، noindex): الكود والمنتج والضمان والصيانة الجاية وحالة الطلب الحيّ")
            .WithDescription("لا سعر ولا اسم عميل ولا هاتفه ولا رقم الطلب. canRequest=false إذا طلب الباب ملغى أو الباب موقوف؛ active=false للباب الموقوف (أُزيل أو استُبدل) بدون موعد صيانة. رمز غير موجود: 404 DoorUnit.NotFound.");
}
