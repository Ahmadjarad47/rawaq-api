using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Production.Queries.GetProductionQueue;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Production.GetProductionQueue;

internal sealed class GetProductionQueueEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("production/queue", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetProductionQueueQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.ProductionView)
            .WithTags(OperationsTags.Production)
            .WithSummary("طابور الإنتاج وتقدير الانتهاء (production.view)")
            .WithDescription("{ capacity, firstWorkDay, rows:[{orderId, orderNo, customerName, doors, dueDate, startDate, etaDate, lateByDays, progress, stage}] } مرتبة بالاستحقاق ثم رقم الطلب عبر أبطأ محطة. مخزّن 60 ثانية.");
}
