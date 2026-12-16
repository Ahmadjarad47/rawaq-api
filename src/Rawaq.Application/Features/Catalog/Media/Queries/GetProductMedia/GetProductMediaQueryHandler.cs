using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetProductMedia;

internal sealed class GetProductMediaQueryHandler(IApplicationDbContext db) : IQueryHandler<GetProductMediaQuery, MediaListResponse>
{
    public async ValueTask<Result<MediaListResponse>> Handle(GetProductMediaQuery query, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().Include(p => p.Colors).FirstOrDefaultAsync(p => p.Id == query.ProductId, cancellationToken);
        if (product is null)
        {
            return ProductErrors.NotFound;
        }

        var live = await db.ProductMedia.AsNoTracking().Where(m => m.ProductId == query.ProductId && m.DeletedAt == null).ToListAsync(cancellationToken);
        return await db.ToListResponseAsync(live, product.ColorCodes, cancellationToken);
    }
}
