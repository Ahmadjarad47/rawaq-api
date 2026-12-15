using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Public.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Public.Queries.GetPublicProduct;

internal sealed class GetPublicProductQueryHandler(IApplicationDbContext db, ProductMediaReader media) : IQueryHandler<GetPublicProductQuery, PublicProduct>
{
    public async ValueTask<Result<PublicProduct>> Handle(GetPublicProductQuery query, CancellationToken cancellationToken)
    {
        var key = query.IdOrSlug.Trim().ToLowerInvariant();
        var products = db.Products.AsNoTracking().Include(p => p.Colors).Where(p => p.Active);
        var product = Guid.TryParse(key, out var id)
            ? await products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            : await products.FirstOrDefaultAsync(p => p.Slug == key, cancellationToken);
        return product is null ? ProductErrors.NotFound : product.ToPublic(await media.DetailAsync(product.Id, publicOnly: true, cancellationToken));
    }
}
