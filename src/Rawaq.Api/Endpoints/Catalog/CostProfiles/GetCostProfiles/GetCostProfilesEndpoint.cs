using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.CostProfiles.Queries.GetCostProfiles;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.CostProfiles.GetCostProfiles;

internal sealed class GetCostProfilesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("cost-profiles", async (bool? active, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetCostProfilesQuery(active), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(CatalogTags.CostProfiles)
            .WithSummary("تكلفة كل منتج (accounting.view): صف لكل منتج حتى بدون ملف (hasProfile=false)")
            .WithDescription("unitCost = (material + labor) × (1 + overhead/100)؛ profit، marginPct، lowMargin (الهامش أقل من 25)؛ bomMaterialCost من قائمة المواد؛ version فاضي إذا ما في ملف.");
}
