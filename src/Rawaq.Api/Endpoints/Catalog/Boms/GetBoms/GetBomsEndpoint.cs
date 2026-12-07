using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Boms.Queries.GetBoms;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Boms.GetBoms;

internal sealed class GetBomsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("boms", async (string? include, ISender sender, CancellationToken ct) => (await sender.Send(new GetBomsQuery(include), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.BomView)
            .WithTags(CatalogTags.Boms)
            .WithSummary("قوائم المواد (bom.view): صف لكل منتج عنده قائمة مع عدد البنود ودقائق المراحل وتكلفة المواد. include=lines يضيف بنود كل قائمة (lines) في نفس الرد")
            .WithDescription("كل صف: productId, productName, lineCount, processMinutes, processTotal, materialCost, costAvailable, version, lines (null بدون include=lines، وإلا نفس بنود GET /boms/{productId}: lineNo, itemId, itemName, unit, qtyPerDoor, wastePct, qtyWithWaste, unitCost, lineCost). include غير lines ← 400. استعلامان أو ثلاثة بغض النظر عن عدد القوائم (JOIN مع المخزون).");
}
