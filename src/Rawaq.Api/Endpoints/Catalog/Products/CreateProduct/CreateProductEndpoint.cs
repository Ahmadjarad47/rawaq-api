using Mediator;
using Rawaq.Api.Endpoints.Catalog.Products.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Products.Commands.CreateProduct;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Products.CreateProduct;

internal sealed class CreateProductEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("products", async (ProductRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateProductCommand(r.ToDraft()), ct))
                    .ToCreatedETagResult(response, x => x.Version, x => $"/api/v1/products/{x.Id}"))
            .RequireAuthorization(Permissions.CatalogCreate)
            .WithTags(CatalogTags.Products)
            .WithSummary("إضافة منتج بألوانه (catalog.create). بدون slug بيتولّد من nameEn (-2، -3 عند التعارض)")
            .WithDescription("العرض 60 إلى 150 سم، الارتفاع 180 إلى 260، السعر أكبر من صفر، لون واحد على الأقل. type و family و colors أكواد موجودة وفعّالة.");
}
