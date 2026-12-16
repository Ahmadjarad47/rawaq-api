using Mediator;
using Rawaq.Api.Endpoints.Catalog.Media.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Commands.ReorderProductMedia;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Media.ReorderProductMedia;

internal sealed class ReorderProductMediaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("products/{id:guid}/media/order", async (Guid id, ReorderProductMediaRequest r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ReorderProductMediaCommand(id, r.Ids), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CatalogEdit)
            .WithTags(MediaTags.Media)
            .WithSummary("ترتيب صور المنتج ومجسّمه (catalog.edit، بدون If-Match): { ids } بكل المعرّفات الحيّة بالترتيب الجديد")
            .WithDescription("{ items } بالترتيب (الغلاف أول). ناقص أو زيادة أو مكرر: 400 Media.OrderMismatch (حدّث القائمة وأعد المحاولة)؛ الترتيب الأخير بيربح. "
                + "لا يغيّر نسخة المنتج. 404 Product.NotFound.");
}
