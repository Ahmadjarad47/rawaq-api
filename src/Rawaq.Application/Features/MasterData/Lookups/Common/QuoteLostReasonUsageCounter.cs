using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Common;

/// <summary>Source <c>quotes</c> (spec 22 R17): the lost quotes that gave this reason.</summary>
internal sealed class QuoteLostReasonUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "quotes";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        var code = target.Code;
        return target.Kind != LookupKinds.LostReason ? Task.FromResult(0) : db.Quotes.CountAsync(q => q.LostReason == code, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind != LookupKinds.LostReason
            ? new Dictionary<string, int>()
            : await db.Quotes.AsNoTracking()
                .Where(q => q.LostReason != null)
                .GroupBy(q => q.LostReason!)
                .Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken);
}
