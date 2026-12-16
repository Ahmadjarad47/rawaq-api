using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Products.Queries.GetProductById;

internal sealed class GetProductByIdQueryHandler(IApplicationDbContext db, ProductMediaReader media) : IQueryHandler<GetProductByIdQuery, ProductResponse>
{
    public async ValueTask<Result<ProductResponse>> Handle(GetProductByIdQuery query, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().Include(p => p.Colors).FirstOrDefaultAsync(p => p.Id == query.Id, cancellationToken);
        return product is null ? ProductErrors.NotFound : product.ToResponse(await media.DetailAsync(product.Id, publicOnly: false, cancellationToken));
    }
}
