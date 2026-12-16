using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Queries.GetProductMedia;

namespace Rawaq.Api.Endpoints.Catalog.Media.GetProductMedia;

internal sealed class GetProductMediaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("products/{id:guid}/media", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProductMediaQuery(id), ct)).ToHttpResult())
            .WithTags(MediaTags.Media)
            .WithSummary("صور المنتج ومجسّمه الحيّة للإدارة (أي مستخدم مسجّل، حتى للمنتج المعطّل): { items } الغلاف أول ثم بالترتيب")
            .WithDescription("كل عنصر فيه version (للـ If-Match بالتعديل والحذف) وcolorOnProduct = false للصورة اللي لونها انشال من المنتج (بتختفي من الموقع). 404 Product.NotFound.");
}
