using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;

namespace Rawaq.Api.Endpoints.Catalog.Media.GetMediaContent;

internal sealed class GetMediaContentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("products/{id:guid}/media/{mediaId:guid}/{variant}", async (Guid id, Guid mediaId, string variant, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetMediaContentQuery(id, mediaId, variant), ct)).ToAdminMediaResult(http))
            .WithTags(MediaTags.Media)
            .WithSummary("ملف من صورة أو مجسّم للإدارة (أي مستخدم مسجّل، حتى للمنتج المعطّل). variant: 480.webp أو 960.webp أو 1600.webp أو 1600.jpg أو model.glb")
            .WithDescription("Content-Type من اسم المقاس، ETag قوي و304 مع If-None-Match، Cache-Control: private, max-age=3600، nosniff وCSP sandbox وCORP same-origin. مقاس مش من نوع الوسيط أو وسيط محذوف: 404 Media.NotFound.");
}
