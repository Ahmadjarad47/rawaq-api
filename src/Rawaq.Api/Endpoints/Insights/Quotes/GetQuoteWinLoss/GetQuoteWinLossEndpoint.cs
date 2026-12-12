using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.Quotes.Queries.GetQuoteWinLoss;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Quotes.GetQuoteWinLoss;

internal sealed class GetQuoteWinLossEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/quotes/win-loss", async (DateOnly? from, DateOnly? to, IClock clock, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var last = to ?? clock.Today;
                return (await sender.Send(new GetQuoteWinLossQuery(from ?? last.AddMonths(-6), last, clock.Today), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl);
            })
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(InsightsTags.Revenue)
            .WithSummary("تقرير الربح والخسارة لعروض الأسعار (quotes.view): from وto (yyyy-MM-dd، حتى 731 يوماً، الافتراضي آخر 6 أشهر)")
            .WithDescription("{ from, to, totals:{created, converted, lost, open, expired, winRatePct, convertedValue, lostValue, avgDaysToConvert}, byReason:[{code, ar, en, count, value, pct}], bySource:[{source, created, converted, lost, winRatePct}], byMonth:[{month, created, converted, lost, winRatePct}] }. المجموعة = العروض المنشأة بالفترة (بتوقيت الكويت). winRatePct = محوّل ÷ (محوّل + خاسر). الخاسر القديم بدون سبب تحت unknown. 400 Insights.InvalidRange. ETag و304.");
}
