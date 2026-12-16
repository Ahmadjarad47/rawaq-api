using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetPublicMediaContent;

internal sealed class GetPublicMediaContentQueryHandler(IApplicationDbContext db, IFileStore store) : IQueryHandler<GetPublicMediaContentQuery, MediaContent>
{
    public async ValueTask<Result<MediaContent>> Handle(GetPublicMediaContentQuery query, CancellationToken cancellationToken)
    {
        if (MediaVariants.Parse(query.Variant) is not { } variant)
        {
            return ProductMediaErrors.NotFound;
        }

        var row = await db.ProductMedia.AsNoTracking()
            .Where(m => m.Id == query.Id && m.DeletedAt == null && db.Products.Any(p => p.Id == m.ProductId && p.Active))
            .Select(m => new { m.ProductId, m.Kind, m.Hash })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null || !string.Equals(row.Hash[..8], query.Hash8, StringComparison.Ordinal))
        {
            return ProductMediaErrors.NotFound;
        }

        var content = await store.OpenAsync(row.ProductId, query.Id, row.Kind, row.Hash, variant, cancellationToken);
        return content is null ? ProductMediaErrors.NotFound : content;
    }
}
