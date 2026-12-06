using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Common;

internal static class SiteProjectChecks
{
    /// <summary>
    /// R11: the sector, family and colour codes exist; a value that is new (on create every value, on update only the ones that changed)
    /// must be active. A project keeps pointing at something that was switched off later.
    /// </summary>
    public static async Task<Result> EnsureReferencesAsync(
        this IApplicationDbContext db, SiteProjectDraft draft, SiteProject? current, CancellationToken cancellationToken)
    {
        var sector = draft.Sector.Trim();
        var family = draft.Family.Trim();
        var color = draft.Color.Trim();

        var found = await db.Lookups.AsNoTracking()
            .Where(l => (l.Kind == LookupKinds.Sector && l.Code == sector)
                || (l.Kind == LookupKinds.DoorFamily && l.Code == family)
                || (l.Kind == LookupKinds.DoorColor && l.Code == color))
            .Select(l => new { l.Kind, l.Code, l.Active })
            .ToListAsync(cancellationToken);

        foreach (var (kind, code, existing) in new[]
        {
            (LookupKinds.Sector, sector, current?.Sector),
            (LookupKinds.DoorFamily, family, current?.Family),
            (LookupKinds.DoorColor, color, current?.Color),
        })
        {
            var item = found.FirstOrDefault(f => f.Kind == kind && f.Code == code);
            if (item is null)
            {
                return SiteProjectErrors.UnknownReference;
            }

            if (!item.Active && existing != code)
            {
                return SiteProjectErrors.InactiveReference;
            }
        }

        return Result.Success();
    }
}
