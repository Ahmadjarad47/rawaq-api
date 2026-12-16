using Mediator;
using Microsoft.AspNetCore.Mvc;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Commands.UploadProductMedia;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Media.UploadProductMedia;

internal sealed class UploadProductMediaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("products/{id:guid}/media", async (
                Guid id, [FromForm] string? kind, [FromForm] string? color, [FromForm] string? altAr, [FromForm] string? altEn, [FromForm] string? tintMaterial, [FromForm] bool? isCover,
                IFormFile? file, HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                var parsedKind = KebabCaseEnum.ParseQuery<MediaKind>(kind, "kind", out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                await using var content = file?.OpenReadStream();
                return (await sender.Send(new UploadProductMediaCommand(id, parsedKind, color, altAr, altEn, tintMaterial, isCover, file?.FileName, content, file?.Length), ct))
                    .ToCreatedETagResult(response, m => m.Version, m => $"/api/v1/products/{id}/media/{m.Id}");
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ProductMediaLimits.MaxRequestBytes))
            .RequireAuthorization(Permissions.CatalogEdit)
            .WithTags(MediaTags.Media)
            .WithSummary("رفع صورة موديل أو مجسّم 3D (multipart/form-data، catalog.edit): kind = photo|model، file، color?، altAr?، altEn?، tintMaterial?، isCover?")
            .WithDescription("201 + Location + ETag. النوع من أول بايتات الملف: photo = JPEG/PNG/WebP (حتى 15MB، أطول ضلع 800px على الأقل) تُعاد ترميزاً إلى WebP 480/960/1600 وJPEG 1600 بلا EXIF؛ "
                + "model = GLB فقط (حتى 25MB) يُفحص بلا تنفيذ ويُحفظ كما هو، ورفع مجسّم جديد يحذف القديم. اللون للصور فقط ومن ألوان المنتج الحالية؛ أول صورة تصير الغلاف، وisCover يأخذ الغلاف من القديمة. "
                + "لا يغيّر نسخة المنتج. 400 Media.Invalid/TypeNotAllowed/TooLarge/Empty/Unreadable/TooSmall/ModelInvalid، 404 Product.NotFound، 409 Media.LimitReached (12 صورة، أو مجسّمين بنفس اللحظة: الحد 1)، 422 Media.ColorNotOnProduct.");
}
