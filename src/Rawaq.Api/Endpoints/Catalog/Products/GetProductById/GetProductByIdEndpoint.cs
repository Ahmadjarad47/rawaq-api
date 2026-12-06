using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Products.Queries.GetProductById;

namespace Rawaq.Api.Endpoints.Catalog.Products.GetProductById;

internal sealed class GetProductByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("products/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProductByIdQuery(id), ct)).ToETagResult(response, p => p.Version))
            .WithTags(CatalogTags.Products)
            .WithSummary("منتج واحد مع ألوانه (ETag)");
}
