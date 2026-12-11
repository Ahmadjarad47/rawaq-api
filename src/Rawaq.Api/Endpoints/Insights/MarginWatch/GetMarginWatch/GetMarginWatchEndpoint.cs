using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Application.Features.Insights.MarginWatch.Queries.GetMarginWatch;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.MarginWatch.GetMarginWatch;

internal sealed class GetMarginWatchEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/margin-watch", async (string? kind, decimal? maxMargin, string? sort, int? page, int? pageSize, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetMarginWatchQuery(new MarginWatchFilter(kind, maxMargin, sort), page ?? 1, pageSize ?? 50), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(InsightsTags.Accounting)
            .WithSummary("تنبيه الهامش (accounting.view): بنود عروض الأسعار المفتوحة وطلبات مرحلة القياس اللي هامشها تحت الحد، مع المادة السبب")
            .WithDescription("kind = quote | order، maxMargin 0..90، sort = margin (الأسوأ أول، افتراضي) | impact (الخسارة بالدينار) | date، page وpageSize. غير ذلك 400 Validation. كل صف: kind, docId, docNo, lineId, lineNo, customerName, productId, productName, color, width, height, qty, price, unitCost, margin, marginBefore, minMargin, lossKwd, reason (materials|price), drivers:[{stockItemId,name,unit,oldCost,newCost,changedAt,source,sourceRef,impactPerDoor}], status, stage, docAt. محسوب لحظياً ومخزّن 10 دقائق (يبطّله أي تغيير بالمخزون أو الـ BOM أو العروض أو الطلبات أو الإعدادات). ETag و304.");
}
