using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.Receivables.Queries.GetReceivablesAging;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.Receivables.GetReceivablesAging;

internal sealed class GetReceivablesAgingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/receivables-aging", async (HttpContext http, IClock clock, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetReceivablesAgingQuery(clock.Today), ct)).ToHashedResult(http, PublicResults.PrivateCacheControl))
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(InsightsTags.Accounting)
            .WithSummary("أعمار الذمم (accounting.view): المتبقي لكل عميل حسب عمر الطلب منذ تاريخه")
            .WithDescription("{ rows:[{customerId,customerName,b30,b60,b90,total}], totals:{b30,b60,b90,total} } بترتيب الإجمالي تنازلياً. b30 حتى 30 يوماً، b60 حتى 60، b90 أكثر. الطلبات الملغاة والمسددة خارجها. ETag و304. مخزّن دقيقتين.");
}
