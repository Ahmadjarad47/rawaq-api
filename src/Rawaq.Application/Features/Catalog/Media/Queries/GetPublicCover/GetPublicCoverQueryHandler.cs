using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetPublicCover;

internal sealed class GetPublicCoverQueryHandler(IApplicationDbContext db, IFileStore store) : IQueryHandler<GetPublicCoverQuery, MediaContent>
{
    public async ValueTask<Result<MediaContent>> Handle(GetPublicCoverQuery query, CancellationToken cancellationToken)
    {
        var slug = query.Slug.Trim().ToLowerInvariant();
        var cover = await (
                from m in db.ProductMedia.AsNoTracking()
                join p in db.Products on m.ProductId equals p.Id
                where p.Slug == slug && p.Active && m.IsCover && m.DeletedAt == null
                      && (m.Color == null || p.Colors.Any(c => c.Color == m.Color))
                select new { m.Id, m.ProductId, m.Kind, m.Hash })
            .FirstOrDefaultAsync(cancellationToken);
        var content = cover is null ? null : await store.OpenAsync(cover.ProductId, cover.Id, cover.Kind, cover.Hash, MediaVariant.Jpg1600, cancellationToken);
        return content is null ? ProductMediaErrors.NotFound : content;
    }
}
