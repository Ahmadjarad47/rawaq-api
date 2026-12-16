using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Commands.DeleteProductMedia;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Media.DeleteProductMedia;

internal sealed class DeleteProductMediaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("products/{id:guid}/media/{mediaId:guid}", async (Guid id, Guid mediaId, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteProductMediaCommand(id, mediaId, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CatalogEdit)
            .WithTags(MediaTags.Media)
            .WithSummary("حذف صورة أو المجسّم (catalog.edit، If-Match على نسخة الوسيط)")
            .WithDescription("204. حذف ناعم (الملفات بينظّفها الكنس اليومي بعد 30 يوم). حذف الغلاف بيخلّي أول صورة بالترتيب غلاف بنفس المعاملة. لا يغيّر نسخة المنتج. "
                + "404 Media.NotFound، 409 Media.CoverConflict، 412، 428.");
}
