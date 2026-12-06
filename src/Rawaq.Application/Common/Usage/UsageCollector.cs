using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Common.Usage;

/// <summary>Adds up the registered counters for one target. Only sources with a count above zero are returned.</summary>
internal static class UsageCollector
{
    public static async Task<IReadOnlyList<UsageEntry>> CollectAsync<TTarget>(
        IEnumerable<IUsageCounter<TTarget>> counters, TTarget target, CancellationToken cancellationToken)
    {
        var entries = new List<UsageEntry>();
        foreach (var counter in counters)
        {
            var n = await counter.CountAsync(target, cancellationToken);
            if (n > 0)
            {
                entries.Add(new UsageEntry(counter.Source, n));
            }
        }

        return entries;
    }
}
