using Mediator;
using Rawaq.Api.Endpoints.Catalog.Media.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Commands.UpdateProductMedia;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Media.UpdateProductMedia;

internal sealed class UpdateProductMediaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("products/{id:guid}/media/{mediaId:guid}", async (Guid id, Guid mediaId, UpdateProductMediaRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(
                        new UpdateProductMediaCommand(id, mediaId, r.ColorSet, r.Color, r.AltArSet, r.AltAr, r.AltEnSet, r.AltEn, r.IsCover, r.TintMaterialSet, r.TintMaterial, version), ct))
                    .ToETagResult(http.Response, m => m.Version))
            .RequireAuthorization(Permissions.CatalogEdit)
            .WithTags(MediaTags.Media)
            .WithSummary("تعديل صورة أو المجسّم (catalog.edit، If-Match على نسخة الوسيط): { color?, altAr?, altEn?, isCover?, tintMaterial? }")
            .WithDescription("الحقل الغايب ما بيتغيّر، وnull بيفضّيه. اللون للصور فقط ومن ألوان المنتج الحالية (لما يتغيّر)؛ isCover: true بياخد الغلاف من القديمة بنفس المعاملة؛ "
                + "tintMaterial للمجسّم فقط ولازم يكون اسم مادة بالملف. لا يغيّر نسخة المنتج. 400 Media.Invalid/ModelInvalid، 404 Product.NotFound/Media.NotFound، "
                + "409 Media.CoverConflict (تغيير غلاف بنفس الوقت)، 412، 422 Media.ColorNotOnProduct، 428.");
}
