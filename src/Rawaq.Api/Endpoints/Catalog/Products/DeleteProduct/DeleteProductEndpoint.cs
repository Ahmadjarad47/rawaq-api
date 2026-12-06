using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Products.Commands.DeleteProduct;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Products.DeleteProduct;

internal sealed class DeleteProductEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("products/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteProductCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CatalogDelete)
            .WithTags(CatalogTags.Products)
            .WithSummary("حذف منتج (catalog.delete، If-Match). المستعمل: 409 Product.InUse مع usage (والبديل التعطيل). غير المستعمل: بيحذف معه ألوانه وملف تكلفته وقائمة مواده");
}
