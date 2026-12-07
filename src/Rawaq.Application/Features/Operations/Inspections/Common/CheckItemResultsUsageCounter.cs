using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>Source <c>inspections</c> for a check item (spec 02 R6): the inspection results that checked it (the pinned <c>item_kind</c>, <c>item_code</c> pair is indexed).</summary>
internal sealed class CheckItemResultsUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "inspections";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        if (target.Kind != LookupKinds.CheckItem)
        {
            return Task.FromResult(0);
        }

        var code = target.Code;
        return db.Set<InspectionResult>().CountAsync(r => r.ItemCode == code, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind == LookupKinds.CheckItem
            ? await db.Set<InspectionResult>().AsNoTracking().GroupBy(r => r.ItemCode).Select(g => new { Code = g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken)
            : new Dictionary<string, int>();
}
