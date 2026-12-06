using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Common;

/// <summary>The rules that need the database: R5 (references of a check item) and R7 (the last active item).</summary>
internal static class LookupChecks
{
    /// <summary>R5: a check item category is an existing defect-category code and every door type code exists.</summary>
    public static async Task<Result> EnsureReferencesAsync(this IApplicationDbContext db, LookupDraft draft, CancellationToken cancellationToken)
    {
        if (draft.Kind != LookupKinds.CheckItem)
        {
            return Result.Success();
        }

        var category = draft.Category?.Trim();
        if (!await db.Lookups.AnyAsync(l => l.Kind == LookupKinds.DefectCategory && l.Code == category, cancellationToken))
        {
            return LookupErrors.UnknownReference;
        }

        var types = (draft.Types ?? []).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (types.Count == 0)
        {
            return Result.Success();
        }

        var known = await db.Lookups.CountAsync(l => l.Kind == LookupKinds.DoorType && types.Contains(l.Code), cancellationToken);
        return known == types.Count ? Result.Success() : LookupErrors.UnknownReference;
    }

    /// <summary>
    /// R7: switching off or deleting the last active door type, family or colour is refused. The advisory lock makes two requests that each
    /// take away a different item of the same kind wait for each other, and the count is read after the lock so the second one sees the first.
    /// Needs a transaction (the command is transactional).
    /// </summary>
    public static async Task<Result> EnsureNotLastActiveAsync(
        this IApplicationDbContext db, IDbLocks locks, Lookup lookup, CancellationToken cancellationToken)
    {
        if (!lookup.Active || !LookupKinds.NeedsOneActive.Contains(lookup.Kind))
        {
            return Result.Success();
        }

        await locks.AcquireAsync($"lookups:last-active:{lookup.Kind}", cancellationToken);
        var kind = lookup.Kind;
        var id = lookup.Id;
        var others = await db.Lookups.CountAsync(l => l.Kind == kind && l.Active && l.Id != id, cancellationToken);
        return others == 0 ? LookupErrors.LastActive : Result.Success();
    }
}
