using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.CostProfiles.Commands.SaveCostProfile;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.CostProfiles.SaveCostProfile;

internal sealed class SaveCostProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("cost-profiles/{productId:guid}", async (
                Guid productId, SaveCostProfileRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var version = http.Request.ReadOptionalIfMatch(out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                var draft = new CostProfileDraft(r.MaterialCost, r.LaborCost, r.OverheadPct);
                return (await sender.Send(new SaveCostProfileCommand(productId, draft, version), ct))
                    .ToUpsertResult(http.Response, x => x.Version, x => $"/api/v1/cost-profiles/{x.ProductId}");
            })
            .RequireAuthorization(Permissions.AccountingEdit)
            .WithTags(CatalogTags.CostProfiles)
            .WithSummary("حفظ ملف تكلفة (accounting.edit، upsert): غير موجود = 201 بدون If-Match، موجود = 200 مع If-Match (428 بدونه)")
            .WithDescription("400 CostProfile.Invalid مع failedRules: material, labor, overhead.");
}
