using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>
/// R7: one save of a cover change. The one live cover is a partial unique index checked row by row, and EF orders the updates of one table by key, not by what they do,
/// so a handler saves the row giving up the cover first and the row taking it second, in one transaction (an <c>ITransactionalCommand</c>).
/// Another request that changed the old cover or the photo to promote in between lost nothing yet: this one gets <see cref="ProductMediaErrors.CoverConflict"/> (409) and rolls back.
/// The target row changed in between is still a stale version (412). Two requests taking a free cover at once meet at the index (23505, mapped to the same 409 by the API).
/// </summary>
internal static class CoverSave
{
    public static async Task<Result> SaveCoverChangeAsync(this IUnitOfWork unitOfWork, ProductMedia target, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException lost) when (lost.Entries.All(e => !ReferenceEquals(e.Entity, target)))
        {
            return ProductMediaErrors.CoverConflict;
        }
    }
}
