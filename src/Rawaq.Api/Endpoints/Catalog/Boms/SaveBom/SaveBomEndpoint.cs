using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Boms.Commands.SaveBom;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Boms.SaveBom;

internal sealed class SaveBomEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("boms/{productId:guid}", async (Guid productId, SaveBomRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var version = http.Request.ReadOptionalIfMatch(out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                var draft = new BomDraft(r.Lines ?? [], r.ProcessMinutes ?? new ProcessMinutes(0, 0, 0, 0));
                return (await sender.Send(new SaveBomCommand(productId, draft, version), ct))
                    .ToUpsertResult(http.Response, x => x.Version, x => $"/api/v1/boms/{x.ProductId}");
            })
            .RequireAuthorization(Permissions.BomEdit)
            .WithTags(CatalogTags.Boms)
            .WithSummary("حفظ قائمة مواد (bom.edit، upsert): الأول = 201 بدون If-Match وبيحتاج bom.create كمان (403)، بعده 200 مع If-Match (428 بدونه)")
            .WithDescription("البنود بتنستبدل كاملة ورقم البند = ترتيبها. 400: Bom.LineItemRequired / QtyInvalid / WasteInvalid / DuplicateItem / TooManyLines / MinutesInvalid. 422 Bom.UnknownStockItem لمادة مش موجودة بالمخزون.");
}
