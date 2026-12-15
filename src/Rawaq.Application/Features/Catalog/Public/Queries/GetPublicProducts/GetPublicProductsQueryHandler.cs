using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Public.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Public.Queries.GetPublicProducts;

internal sealed class GetPublicProductsQueryHandler(IApplicationDbContext db, ProductMediaReader media)
    : IQueryHandler<GetPublicProductsQuery, IReadOnlyList<PublicProductListItem>>
{
    public async ValueTask<Result<IReadOnlyList<PublicProductListItem>>> Handle(GetPublicProductsQuery query, CancellationToken cancellationToken)
    {
        var products = db.Products.AsNoTracking().Include(p => p.Colors).Where(p => p.Active);
        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var type = query.Type.Trim();
            products = products.Where(p => p.Type == type);
        }

        if (!string.IsNullOrWhiteSpace(query.Family))
        {
            var family = query.Family.Trim();
            products = products.Where(p => p.Family == family);
        }

        var list = await products.OrderBy(p => p.Type).ThenBy(p => p.Family).ThenBy(p => p.Price).ThenBy(p => p.Id).ToListAsync(cancellationToken);
        var summaries = await media.SummariesAsync([.. list.Select(p => p.Id)], publicOnly: true, cancellationToken);
        IReadOnlyList<PublicProductListItem> result = [.. list.Select(p => p.ToPublicListItem(summaries[p.Id]))];
        return Result.Success(result);
    }
}
