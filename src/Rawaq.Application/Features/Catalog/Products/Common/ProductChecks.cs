using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Catalog.Products.Common;

/// <summary>The product rules that need the database: R3 and R4 (references) and R5 (slug).</summary>
internal static class ProductChecks
{
    /// <summary>
    /// R3, R4: the type, family and colour codes exist; a value that is new (on create every value, on update only the ones that changed or were
    /// added) must be active. A product keeps pointing at something that was switched off later.
    /// </summary>
    public static async Task<Result> EnsureReferencesAsync(
        this IApplicationDbContext db, ProductDraft draft, Product? current, CancellationToken cancellationToken)
    {
        var type = draft.Type.Trim();
        var family = draft.Family.Trim();
        var colors = draft.Colors.Select(c => c.Trim()).Distinct(StringComparer.Ordinal).ToList();

        var found = await db.Lookups.AsNoTracking()
            .Where(l => (l.Kind == LookupKinds.DoorType && l.Code == type)
                || (l.Kind == LookupKinds.DoorFamily && l.Code == family)
                || (l.Kind == LookupKinds.DoorColor && colors.Contains(l.Code)))
            .Select(l => new { l.Kind, l.Code, l.Active })
            .ToListAsync(cancellationToken);

        var typeItem = found.FirstOrDefault(f => f.Kind == LookupKinds.DoorType && f.Code == type);
        var familyItem = found.FirstOrDefault(f => f.Kind == LookupKinds.DoorFamily && f.Code == family);
        if (typeItem is null || familyItem is null)
        {
            return ProductErrors.UnknownReference;
        }

        var colorItems = found.Where(f => f.Kind == LookupKinds.DoorColor).ToList();
        if (colorItems.Count != colors.Count)
        {
            return ProductErrors.UnknownColor;
        }

        var existingColors = current?.Colors.Select(c => c.Color).ToHashSet(StringComparer.Ordinal) ?? [];
        var inactive = (!typeItem.Active && current?.Type != type)
            || (!familyItem.Active && current?.Family != family)
            || colorItems.Any(c => !c.Active && !existingColors.Contains(c.Code));
        return inactive ? ProductErrors.InactiveReference : Result.Success();
    }

    /// <summary>
    /// R5: the slug the product will have. A given slug must be free; a missing one is made from the English name on create (with <c>-2</c>,
    /// <c>-3</c>... when taken) and kept as it is on update.
    /// </summary>
    public static async Task<Result<string>> ResolveSlugAsync(
        this IApplicationDbContext db, ProductDraft draft, Product? current, CancellationToken cancellationToken)
    {
        if (draft.Slug is { } given)
        {
            var slug = given.Trim();
            var id = current?.Id;
            return await db.Products.AnyAsync(p => p.Slug == slug && p.Id != id, cancellationToken)
                ? ProductErrors.SlugTaken
                : slug;
        }

        if (current is not null)
        {
            return current.Slug;
        }

        var taken = await db.Products.Select(p => p.Slug).ToListAsync(cancellationToken);
        return ProductSlug.Make(draft.NameEn, taken);
    }
}
