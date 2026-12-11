using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>R9 (part 23): adds the price-history row of a cost change in the caller's transaction, and only when the cost really changed. Nothing is saved here.</summary>
internal sealed class CostChangeRecorder(IApplicationDbContext db, IClock clock, IUserContext user)
{
    /// <summary>The row that was added, or null when <paramref name="newCost"/> is the same as <paramref name="oldCost"/>.</summary>
    public CostChange? Record(Guid stockItemId, decimal oldCost, decimal newCost, CostChangeSource source, Guid? sourceId = null, string? sourceRef = null)
    {
        var change = CostChange.Record(stockItemId, oldCost, newCost, source, sourceId, sourceRef, clock.UtcNow, user.UserId);
        if (change is not null)
        {
            db.CostChanges.Add(change);
        }

        return change;
    }
}
