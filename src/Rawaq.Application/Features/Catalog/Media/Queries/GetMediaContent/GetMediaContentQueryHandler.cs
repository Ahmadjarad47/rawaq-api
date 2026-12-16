using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;

internal sealed class GetMediaContentQueryHandler(IApplicationDbContext db, IFileStore store) : IQueryHandler<GetMediaContentQuery, MediaContent>
{
    public async ValueTask<Result<MediaContent>> Handle(GetMediaContentQuery query, CancellationToken cancellationToken)
    {
        if (MediaVariants.Parse(query.Variant) is not { } variant)
        {
            return ProductMediaErrors.NotFound;
        }

        var row = await db.ProductMedia.AsNoTracking()
            .Where(m => m.Id == query.MediaId && m.ProductId == query.ProductId && m.DeletedAt == null)
            .Select(m => new { m.Kind, m.Hash })
            .FirstOrDefaultAsync(cancellationToken);
        var content = row is null ? null : await store.OpenAsync(query.ProductId, query.MediaId, row.Kind, row.Hash, variant, cancellationToken);
        return content is null ? ProductMediaErrors.NotFound : content;
    }
}
