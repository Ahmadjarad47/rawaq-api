using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetStickerSheetPdf;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.DoorUnits.GetStickerSheetPdf;

internal sealed class GetStickerSheetPdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/{id:guid}/door-units/stickers.pdf", async (Guid id, string? layout, Guid[]? unitIds, bool? cutLines, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStickerSheetPdfQuery(id, layout, unitIds, cutLines ?? false), ct)).ToPdfResult())
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.DoorUnits)
            .WithSummary("ورقة ستيكرات QR لأبواب الطلب PDF (aftersales.view): layout=a4-24|label-100x60، unitIds لطباعة جزء، cutLines=true لخطوط القص")
            .WithDescription("stickers-ORD-YYYY-NNNNN.pdf، ثنائية اللغة دائماً. a4-24: 24 ستيكر بالصفحة (3×8، 63.5×33.9 مم)، label-100x60: صفحة لكل ستيكر. الـ QR يحمل {PublicSite:BaseUrl}/d/{token} فقط. layout غير معروف 400 Document.InvalidLayout، طلب بلا أبواب 409 DoorUnit.NoneForOrder.");
}
