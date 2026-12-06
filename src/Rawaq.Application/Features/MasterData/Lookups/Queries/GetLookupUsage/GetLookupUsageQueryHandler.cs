using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookupUsage;

internal sealed class GetLookupUsageQueryHandler(IApplicationDbContext db, IEnumerable<ILookupUsageCounter> counters)
    : IQueryHandler<GetLookupUsageQuery, IReadOnlyDictionary<string, IReadOnlyList<UsageEntry>>>
{
    public async ValueTask<Result<IReadOnlyDictionary<string, IReadOnlyList<UsageEntry>>>> Handle(
        GetLookupUsageQuery query, CancellationToken cancellationToken)
    {
        if (!LookupKinds.IsKnown(query.Kind))
        {
            return LookupErrors.KindInvalid;
        }

        var codes = await db.Lookups.AsNoTracking().Where(l => l.Kind == query.Kind)
            .OrderBy(l => l.SortOrder).ThenBy(l => l.Code).Select(l => l.Code).ToListAsync(cancellationToken);
        var usage = codes.ToDictionary(c => c, _ => new List<UsageEntry>());

        foreach (var counter in counters)
        {
            foreach (var (code, n) in await counter.CountByCodeAsync(query.Kind, cancellationToken))
            {
                if (n > 0 && usage.TryGetValue(code, out var list))
                {
                    list.Add(new UsageEntry(counter.Source, n));
                }
            }
        }

        IReadOnlyDictionary<string, IReadOnlyList<UsageEntry>> result =
            usage.ToDictionary(p => p.Key, p => (IReadOnlyList<UsageEntry>)p.Value);
        return Result.Success(result);
    }
}
