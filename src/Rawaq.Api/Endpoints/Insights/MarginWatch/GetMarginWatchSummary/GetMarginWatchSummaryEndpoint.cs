using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Insights.MarginWatch.Queries.GetMarginWatchSummary;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.MarginWatch.GetMarginWatchSummary;

internal sealed class GetMarginWatchSummaryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/margin-watch/summary", async (HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetMarginWatchSummaryQuery(), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(InsightsTags.Accounting)
            .WithSummary("ملخّص تنبيه الهامش لبطاقة لوحة التحكم (accounting.view)")
            .WithDescription("{ below, quotes, orders, uncosted, lossKwd, minMargin, worst:{margin, docNo}|null, lastCostChangeAt|null }. uncosted = بنود مراقبة بلا BOM وبلا ملف تكلفة (ما بتظهر بالقائمة). مخزّن 10 دقائق. ETag و304.");
}
