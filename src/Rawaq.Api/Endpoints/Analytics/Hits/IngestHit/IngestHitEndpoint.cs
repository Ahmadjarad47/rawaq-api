using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Analytics.Hits.Commands.IngestHit;

namespace Rawaq.Api.Endpoints.Analytics.Hits.IngestHit;

internal sealed class IngestHitEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("public/analytics/hits", async (HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var suppressed = TrackingSignals.ShouldNotTrack(http.Request);
                var body = await ReadBodyAsync(http.Request, ct);
                return (await sender.Send(new IngestHitCommand(body, suppressed), ct)).ToHttpResult();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.AnalyticsIngest)
            .WithTags(AnalyticsTags.Hits)
            .WithSummary("زيارة صفحة (مجهول، sendBeacon): { sessionId, page, source, device, step, region? } بـ text/plain أو JSON، حتى 2 كيلوبايت")
            .WithDescription("204 دائماً عند النجاح (وعند DNT أو Sec-GPC أو روبوت بدون تسجيل). sessionId من 16 إلى 64 حرفاً [A-Za-z0-9_-]. page وsource وdevice وstep وregion من القوائم المسموحة (region اختياري ويصير unknown). الوقت من الخادم، ولا يُخزَّن IP ولا User-Agent. 400 Analytics.InvalidBody أو Analytics.InvalidHit. حد المعدل analytics-ingest.");

    /// <summary>The body as text, or null when it is longer than the limit (the command answers <c>Analytics.InvalidBody</c>).</summary>
    private static async Task<string?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        var buffer = new byte[IngestHitCommand.MaxBodyBytes + 1];
        var read = 0;
        while (read < buffer.Length)
        {
            var count = await request.Body.ReadAsync(buffer.AsMemory(read), cancellationToken);
            if (count == 0)
            {
                break;
            }

            read += count;
        }

        return read > IngestHitCommand.MaxBodyBytes ? null : System.Text.Encoding.UTF8.GetString(buffer, 0, read);
    }
}
