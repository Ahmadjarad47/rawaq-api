using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Insights.CostChanges.Queries.GetCostChanges;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.CostChanges.GetCostChanges;

internal sealed class GetCostChangesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/cost-changes", async (DateOnly? from, DateOnly? to, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetCostChangesQuery(from, to, page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(InsightsTags.Accounting)
            .WithSummary("آخر تغييرات أسعار المواد (accounting.view): from وto (yyyy-MM-dd) اختيارية، الأحدث أول")
            .WithDescription("{ items:[{ stockItemId, itemName, unit, oldCost, newCost, changePct, source (manual|po-receive|import), sourceRef, changedAt, changedByName }], page, pageSize, total }.");
}
