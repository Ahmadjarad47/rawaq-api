using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>The stock item rules that need the database: the category lookup (exists, and is active when new) and the material key being free (R8).</summary>
internal static class StockItemChecks
{
    /// <summary>
    /// The <c>stock-category</c> code exists; a category that is new for the item (on create every one, on update only a changed one) must be active, so an item keeps pointing at a
    /// category that was switched off later.
    /// </summary>
    public static async Task<Result> EnsureCategoryAsync(this IApplicationDbContext db, string category, string? currentCategory, CancellationToken cancellationToken)
    {
        var code = category.Trim();
        var lookup = await db.Lookups.AsNoTracking()
            .Where(l => l.Kind == LookupKinds.StockCategory && l.Code == code)
            .Select(l => new { l.Active })
            .FirstOrDefaultAsync(cancellationToken);
        if (lookup is null)
        {
            return StockItemErrors.UnknownCategory;
        }

        return !lookup.Active && currentCategory != code ? StockItemErrors.InactiveCategory : Result.Success();
    }

    /// <summary>R8: no other item has this material key.</summary>
    public static async Task<Result> EnsureMaterialKeyFreeAsync(this IApplicationDbContext db, string? key, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (key is null)
        {
            return Result.Success();
        }

        var taken = await db.StockItems.AnyAsync(i => i.MaterialKey == key && i.Id != exceptId, cancellationToken);
        return taken ? StockItemErrors.MaterialKeyTaken : Result.Success();
    }
}
