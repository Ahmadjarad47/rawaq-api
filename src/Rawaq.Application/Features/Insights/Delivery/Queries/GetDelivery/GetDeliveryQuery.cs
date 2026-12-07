using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Delivery.Common;

namespace Rawaq.Application.Features.Insights.Delivery.Queries.GetDelivery;

/// <summary>R13: the delivery counters for <c>Date</c> (today in Kuwait unless the caller names a day; the endpoint fills it from the clock). Cached 60 seconds under <c>reports</c> and <c>jobs</c>.</summary>
public sealed record GetDeliveryQuery(DateOnly Date) : ICachedQuery<DeliveryResponse>
{
    public string CacheKey => CacheKeys.For("insights", "delivery:" + Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public IReadOnlyCollection<string> Tags => ["reports", "jobs"];

    public TimeSpan? Duration => TimeSpan.FromSeconds(60);
}
