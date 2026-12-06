using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Application.Features.Catalog.Products.Queries.GetProducts;

namespace Rawaq.Api.Endpoints.Catalog.Products.GetProducts;

internal sealed class GetProductsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("products", async (
                bool? active, string? type, string? family, string? q, string? sort, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProductsQuery(new ProductFilter(active, type, family, q, sort), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .WithTags(CatalogTags.Products)
            .WithSummary("قائمة المنتجات (صفحات، أي مستخدم مسجّل). الفرز: name, price, type, family؛ أو -field للتنازلي")
            .WithDescription("كل منتج فيه colors و hasBom و hasCostProfile و version. البحث الحر q (الاسم والرابط) لا يُخزَّن بالكاش.");
}
