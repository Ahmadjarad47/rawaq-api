using Mediator;
using Rawaq.Api.Endpoints.Catalog.Products.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Products.Commands.UpdateProduct;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Products.UpdateProduct;

internal sealed class UpdateProductEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("products/{id:guid}", async (Guid id, ProductRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateProductCommand(id, r.ToDraft(), version), ct)).ToETagResult(http.Response, x => x.Version))
            .RequireAuthorization(Permissions.CatalogEdit)
            .WithTags(CatalogTags.Products)
            .WithSummary("تعديل منتج (catalog.edit، If-Match). التفعيل والتعطيل بـ active. اللون أو العائلة المعطّلة القديمة مسموحة، الجديدة لازم تكون فعّالة");
}
