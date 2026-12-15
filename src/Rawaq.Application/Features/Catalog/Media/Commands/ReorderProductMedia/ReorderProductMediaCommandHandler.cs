using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Commands.ReorderProductMedia;

/// <summary>
/// Two orders of one product sent at once queue on a transaction lock, so the second reads the rows the first saved and wins (R8) instead of failing on their new versions.
/// </summary>
internal sealed class ReorderProductMediaCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IClock clock, IUserContext user)
    : ICommandHandler<ReorderProductMediaCommand, MediaListResponse>
{
    public async ValueTask<Result<MediaListResponse>> Handle(ReorderProductMediaCommand command, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().Include(p => p.Colors).FirstOrDefaultAsync(p => p.Id == command.ProductId, cancellationToken);
        if (product is null)
        {
            return ProductErrors.NotFound;
        }

        await locks.AcquireAsync("product-media-order:" + command.ProductId, cancellationToken);
        var live = await db.ProductMedia.Where(m => m.ProductId == command.ProductId && m.DeletedAt == null).ToDictionaryAsync(m => m.Id, cancellationToken);
        var ids = command.Ids ?? [];
        if (ids.Count != live.Count || ids.Distinct().Count() != ids.Count || !ids.All(live.ContainsKey))
        {
            return ProductMediaErrors.OrderMismatch;
        }

        // At most 12 photos and one model, so the place always fits in 0..99.
        var now = clock.UtcNow;
        for (var place = 0; place < ids.Count; place++)
        {
            live[ids[place]].MoveTo((short)place, now, user.UserId);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await db.ToListResponseAsync(live.Values, product.ColorCodes, cancellationToken);
    }
}
