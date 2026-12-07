using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Production.Queries.GetProductionLoad;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Production.GetProductionLoad;

internal sealed class GetProductionLoadEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("production/load", async (DateOnly? from, int? days, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProductionLoadQuery(from, days), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.ProductionView)
            .WithTags(OperationsTags.Production)
            .WithSummary("حمل المحطات (production.view): from (اليوم افتراضياً) وdays أيام العمل التالية (1..60، 14 افتراضياً)")
            .WithDescription("{ capacity, days:[date], stations:[{ station, days:[{date, planned, capacity, over, pct}] }] }. أيام العمل من إعدادات الإنتاج. أبواب كل طلب فعّال في المرحلة 0 أو 1 توزَّع بالتساوي على أيام العمل حتى تاريخ استحقاقه (المتأخر كله اليوم الأول). مخزّن 60 ثانية.");
}
