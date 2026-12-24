using System.Diagnostics;
using Mediator;
using Rawaq.Api.Endpoints.Sales.Tracking.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Tracking.Commands.LookupTracking;

namespace Rawaq.Api.Endpoints.Sales.Tracking.LookupTracking;

internal sealed class LookupTrackingEndpoint : IEndpoint
{
    /// <summary>R11: no answer, found or not, leaves before this, so the timing does not tell whether an order number exists.</summary>
    public static readonly TimeSpan MinAnswerTime = TimeSpan.FromMilliseconds(600);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("public/track/lookup", async (LookupTrackingRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var started = Stopwatch.GetTimestamp();
                var result = await sender.Send(new LookupTrackingCommand(r.OrderNo, r.Phone, r.Email), ct);
                var left = MinAnswerTime - Stopwatch.GetElapsedTime(started);
                if (left > TimeSpan.Zero)
                {
                    await Task.Delay(left, ct);
                }

                http.Response.Headers.CacheControl = "no-store";
                return result.ToHttpResult();
            })
            .AddEndpointFilter<BodySizeLimitFilter>()
            .AddEndpointFilter<HoneypotFilter>()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(BodySizeLimitFilter.MaxBytes))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicWrite)
            .WithTags(SalesTags.PublicTracking)
            .WithSummary("البحث العام عن طلب برقمه وهاتف العميل (مجهول، public-write، فخ، 32KB، زمن رد ثابت 600ms على الأقل)")
            .WithDescription("{ orderNo, phone, email, website } ← 200 { token } عند التطابق (الرقم + هاتف العميل بأي صيغة + الرابط فعّال)؛ 404 Tracking.NotFound لغير ذلك بالرد نفسه؛ 400 Tracking.LookupInvalid مع failedRules (orderNo، phone، email)؛ والبريد بينحفظ عند التطابق فقط إذا ما كان في بريد مسجّل؛ 204 للفخ.");
}
