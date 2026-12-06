using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Common;

/// <summary>Source <c>check-items</c>: the check items that point at a defect category.</summary>
internal sealed class CheckItemUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "check-items";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken) =>
        target.Kind != LookupKinds.DefectCategory
            ? Task.FromResult(0)
            : db.Lookups.CountAsync(l => l.Kind == LookupKinds.CheckItem && l.Category == target.Code, cancellationToken);

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind != LookupKinds.DefectCategory
            ? new Dictionary<string, int>()
            : await db.Lookups.AsNoTracking()
                .Where(l => l.Kind == LookupKinds.CheckItem && l.Category != null)
                .GroupBy(l => l.Category!)
                .Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken);
}
