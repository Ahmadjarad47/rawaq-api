using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Receivables.Common;

namespace Rawaq.Application.Features.Insights.Receivables.Queries.GetReceivablesAging;

/// <summary>R10: the unpaid amounts by customer and age since the order date, as of <c>Today</c> (Kuwait). Cached 2 minutes under <c>reports</c> and <c>orders</c>; the date is in the key.</summary>
public sealed record GetReceivablesAgingQuery(DateOnly Today) : ICachedQuery<ReceivablesAgingResponse>
{
    public string CacheKey => CacheKeys.For("insights", "aging:" + Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public IReadOnlyCollection<string> Tags => ["reports", "orders"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(2);
}
